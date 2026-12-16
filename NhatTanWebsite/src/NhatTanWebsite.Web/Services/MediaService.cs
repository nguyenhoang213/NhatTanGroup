using Microsoft.EntityFrameworkCore;
using NhatTanWebsite.Data;
using NhatTanWebsite.Domain;
using SkiaSharp;

namespace NhatTanWebsite.Services;

public sealed class MediaService(WebsiteDbContext db, IConfiguration config, IWebHostEnvironment env)
{
    public string Root
    {
        get
        {
            var root=Path.GetFullPath(config["Website:DataRoot"] ?? "App_Data", env.ContentRootPath);
            var web=Path.GetFullPath(env.WebRootPath??Path.Combine(env.ContentRootPath,"wwwroot"));
            if(root.Equals(web,StringComparison.OrdinalIgnoreCase)||root.StartsWith(web+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("DataRoot phải nằm ngoài wwwroot.");
            return root;
        }
    }
    public string PathFor(string folder, string file)
    {
        if (Path.GetFileName(file) != file || string.IsNullOrWhiteSpace(file)) throw new ArgumentException("Tên tệp không hợp lệ.");
        return Path.Combine(Root, folder, file);
    }
    public async Task<MediaAsset> Upload(IFormFile file, string folder, CancellationToken ct)
    {
        if (file.Length is <= 0 or > 10485760) throw new ArgumentException("Ảnh phải nhỏ hơn 10 MB.");
        if (!new[] { "image/jpeg", "image/png", "image/webp" }.Contains(file.ContentType)) throw new ArgumentException("Chỉ chấp nhận JPEG, PNG hoặc WebP.");
        if(!new[]{".jpg",".jpeg",".png",".webp"}.Contains(Path.GetExtension(file.FileName).ToLowerInvariant()))throw new ArgumentException("Phần mở rộng ảnh không hợp lệ.");
        await using var stream = file.OpenReadStream();
        using var bytes = new MemoryStream(); await stream.CopyToAsync(bytes, ct);
        using var encoded = SKData.CreateCopy(bytes.ToArray());
        using var codec = SKCodec.Create(encoded) ?? throw new ArgumentException("Không đọc được ảnh.");
        var info = codec.Info;
        if ((long)info.Width * info.Height > 40000000) throw new ArgumentException("Ảnh vượt quá 40 megapixel.");
        var format = codec.EncodedFormat switch { SKEncodedImageFormat.Jpeg => "image/jpeg", SKEncodedImageFormat.Png => "image/png", SKEncodedImageFormat.Webp => "image/webp", _ => "" };
        if (format != file.ContentType) throw new ArgumentException("MIME không khớp nội dung ảnh.");
        using var image = SKBitmap.Decode(codec) ?? throw new ArgumentException("Ảnh bị hỏng.");
        var id = Guid.NewGuid();
        var name=Path.GetFileName(file.FileName);if(name.Length>200)name=name[..200];
        var asset = new MediaAsset { Id=id, Name=name, Folder=folder.Length <= 120 ? folder : "Chung", Width=image.Width, Height=image.Height,
            OriginalFile=$"{id:N}.original", WebFile=$"{id:N}.webp", ThumbnailFile=$"{id:N}.thumb.webp" };
        Directory.CreateDirectory(Path.Combine(Root, "media"));
        var paths = new[] { asset.OriginalFile, asset.WebFile, asset.ThumbnailFile }.Select(x => PathFor("media", x)).ToArray();
        try
        {
            await File.WriteAllBytesAsync(paths[0], bytes.ToArray(), ct);
            using var oriented = Orient(image, codec.EncodedOrigin);
            await File.WriteAllBytesAsync(paths[1], Encode(oriented,2200,85),ct);
            await File.WriteAllBytesAsync(paths[2], Encode(oriented,600,80),ct);
            db.Media.Add(asset); await db.SaveChangesAsync(ct);
            return asset;
        }
        catch { foreach (var path in paths) if (File.Exists(path)) File.Delete(path); throw; }
    }
    private static SKBitmap Orient(SKBitmap image, SKEncodedOrigin origin)
    {
        var swap = (int)origin >= 5;
        var result = new SKBitmap(swap?image.Height:image.Width,swap?image.Width:image.Height);
        using var canvas = new SKCanvas(result);
        switch(origin)
        {
            case SKEncodedOrigin.TopRight: canvas.Translate(result.Width,0);canvas.Scale(-1,1);break;
            case SKEncodedOrigin.BottomRight: canvas.Translate(result.Width,result.Height);canvas.RotateDegrees(180);break;
            case SKEncodedOrigin.BottomLeft: canvas.Translate(0,result.Height);canvas.Scale(1,-1);break;
            case SKEncodedOrigin.LeftTop: canvas.Scale(-1,1);canvas.RotateDegrees(90);break;
            case SKEncodedOrigin.RightTop: canvas.Translate(result.Width,0);canvas.RotateDegrees(90);break;
            case SKEncodedOrigin.RightBottom: canvas.Translate(result.Width,result.Height);canvas.Scale(-1,1);canvas.RotateDegrees(90);break;
            case SKEncodedOrigin.LeftBottom: canvas.Translate(0,result.Height);canvas.RotateDegrees(-90);break;
        }
        using var orientedImage=SKImage.FromBitmap(image);
        canvas.DrawImage(orientedImage,0,0,new SKSamplingOptions(SKFilterMode.Linear));return result;
    }
    private static byte[] Encode(SKBitmap image,int max,int quality)
    {
        var ratio=Math.Min(1d,(double)max/Math.Max(image.Width,image.Height));
        using var resized=image.Resize(new SKImageInfo(Math.Max(1,(int)(image.Width*ratio)),Math.Max(1,(int)(image.Height*ratio))),new SKSamplingOptions(SKFilterMode.Linear,SKMipmapMode.Linear));
        using var encoded=resized.Encode(SKEncodedImageFormat.Webp,quality);
        return encoded.ToArray();
    }
    public async Task<MediaAsset> Crop(MediaAsset asset,int width,int height,CancellationToken ct)
    {
        using var source=SKBitmap.Decode(await File.ReadAllBytesAsync(PathFor("media",asset.WebFile),ct));
        using var output=new SKBitmap(width,height);
        using(var canvas=new SKCanvas(output))
        {
            var scale=Math.Max((float)width/source.Width,(float)height/source.Height);
            var w=source.Width*scale;var h=source.Height*scale;
            using var paint=new SKPaint { IsAntialias=true };
            using var image=SKImage.FromBitmap(source);
            canvas.DrawImage(image,new SKRect((width-w)/2,(height-h)/2,(width+w)/2,(height+h)/2),new SKSamplingOptions(SKFilterMode.Linear),paint);
        }
        using var encoded=output.Encode(SKEncodedImageFormat.Webp,90);
        await using var buffer=new MemoryStream(encoded.ToArray());
        var file=new FormFile(buffer,0,buffer.Length,"files",asset.Name+"-crop.webp") { Headers=new HeaderDictionary(),ContentType="image/webp" };
        var derived=await Upload(file,asset.Folder,ct);derived.Alt=asset.Alt;derived.Description=asset.Description;
        return derived;
    }
    public async Task<bool> InUse(Guid id)
    {
        var value = id.ToString();
        return await db.Contents.AnyAsync(x => x.DraftJson.Contains(value) || (x.PublishedJson != null && x.PublishedJson.Contains(value)) || (x.ScheduledJson != null && x.ScheduledJson.Contains(value))) ||
            await db.Revisions.AnyAsync(x => x.Json.Contains(value));
    }
    public async Task<string> SaveCv(IFormFile file, CancellationToken ct)
    {
        if (file.Length is < 5 or > 5242880 || file.ContentType != "application/pdf" || !file.FileName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("CV phải là PDF, tối đa 5 MB.");
        await using var stream = file.OpenReadStream();
        var magic = new byte[5];
        await stream.ReadExactlyAsync(magic, ct);
        if (System.Text.Encoding.ASCII.GetString(magic) != "%PDF-") throw new ArgumentException("Tệp PDF không hợp lệ.");
        stream.Position=0;
        Directory.CreateDirectory(Path.Combine(Root, "cv"));
        var name=$"{Guid.NewGuid():N}.pdf";
        await using var output = File.Create(PathFor("cv", name));
        await stream.CopyToAsync(output, ct);
        return name;
    }
}
