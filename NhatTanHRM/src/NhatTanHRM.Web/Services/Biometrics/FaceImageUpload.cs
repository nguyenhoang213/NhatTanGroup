using System.Security.Cryptography;
using SkiaSharp;

namespace NhatTanHRM.Services.Biometrics;

public static class FaceImageUpload
{
    public const int MaximumUploadBytes=5*1024*1024;
    public static async Task<byte[]> Read(IFormFile file,CancellationToken ct)
    {
        if(file.Length is <=0 or >MaximumUploadBytes)throw new RequestRuleException("Chọn ảnh JPEG/PNG tối đa 5 MB.");
        var extension=Path.GetExtension(file.FileName).ToLowerInvariant();
        if(extension is not (".jpg" or ".jpeg" or ".png"))throw new RequestRuleException("Chỉ hỗ trợ ảnh JPEG hoặc PNG.");
        using var input=new MemoryStream();
        await using(var stream=file.OpenReadStream())
        {
            var buffer=new byte[16384];
            try
            {
                int read;while((read=await stream.ReadAsync(buffer,ct))>0)
                {if(input.Length+read>MaximumUploadBytes)throw new RequestRuleException("Ảnh vượt giới hạn 5 MB.");await input.WriteAsync(buffer.AsMemory(0,read),ct);}
            }
            finally{CryptographicOperations.ZeroMemory(buffer);}
        }
        try
        {
            input.Position=0;
            using var codec=SKCodec.Create(input);
            if(codec==null||codec.EncodedFormat is not (SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Png))throw new RequestRuleException("Nội dung tệp không phải JPEG/PNG hợp lệ.");
            var info=codec.Info;
            if(info.Width<120||info.Height<120||info.Width>8192||info.Height>8192||(long)info.Width*info.Height>24000000)
                throw new RequestRuleException("Ảnh cần từ 120×120 đến 8192×8192, tối đa 24 triệu điểm ảnh.");
            using var decoded=new SKBitmap(new SKImageInfo(info.Width,info.Height,SKColorType.Rgba8888,SKAlphaType.Premul));
            if(codec.GetPixels(decoded.Info,decoded.GetPixels())!=SKCodecResult.Success)throw new RequestRuleException("Ảnh bị hỏng hoặc chưa đầy đủ. Hãy chụp/tải lại.");
            ct.ThrowIfCancellationRequested();
            var rotated=codec.EncodedOrigin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
            var width=rotated?info.Height:info.Width;var height=rotated?info.Width:info.Height;
            var scale=Math.Min(1f,1024f/Math.Max(width,height));
            using var normalized=new SKBitmap(Math.Max(1,(int)(width*scale)),Math.Max(1,(int)(height*scale)));
            using(var canvas=new SKCanvas(normalized))
            {
                canvas.Clear(SKColors.White);
                var matrix=codec.EncodedOrigin switch
                {
                    SKEncodedOrigin.TopRight=>new SKMatrix{ScaleX=-1,ScaleY=1,TransX=info.Width,Persp2=1},
                    SKEncodedOrigin.BottomRight=>new SKMatrix{ScaleX=-1,ScaleY=-1,TransX=info.Width,TransY=info.Height,Persp2=1},
                    SKEncodedOrigin.BottomLeft=>new SKMatrix{ScaleX=1,ScaleY=-1,TransY=info.Height,Persp2=1},
                    SKEncodedOrigin.LeftTop=>new SKMatrix{SkewX=1,SkewY=1,Persp2=1},
                    SKEncodedOrigin.RightTop=>new SKMatrix{SkewX=-1,SkewY=1,TransX=info.Height,Persp2=1},
                    SKEncodedOrigin.RightBottom=>new SKMatrix{SkewX=-1,SkewY=-1,TransX=info.Height,TransY=info.Width,Persp2=1},
                    SKEncodedOrigin.LeftBottom=>new SKMatrix{SkewX=1,SkewY=-1,TransY=info.Width,Persp2=1},
                    _=>SKMatrix.CreateIdentity()
                };
                matrix.ScaleX*=scale;matrix.ScaleY*=scale;matrix.SkewX*=scale;matrix.SkewY*=scale;matrix.TransX*=scale;matrix.TransY*=scale;
                canvas.SetMatrix(matrix);canvas.DrawBitmap(decoded,0,0,new SKSamplingOptions(SKFilterMode.Linear));
            }
            using var image=SKImage.FromBitmap(normalized);
            using var output=image.Encode(SKEncodedImageFormat.Jpeg,88);
            if(output==null||output.Size>FacePayload.MaximumImageBytes)throw new RequestRuleException("Ảnh sau chuẩn hóa vẫn vượt 1 MB. Chọn ảnh nhỏ hơn.");
            // Re-encoding raster pixels strips EXIF/GPS and all source metadata.
            return output.ToArray();
        }
        catch(Exception error) when(error is ArgumentException or InvalidOperationException)
        {throw new RequestRuleException("Không đọc được nội dung ảnh. Chọn lại ảnh JPEG/PNG hợp lệ.");}
        finally{if(input.TryGetBuffer(out var data))CryptographicOperations.ZeroMemory(data.AsSpan());}
    }
}
