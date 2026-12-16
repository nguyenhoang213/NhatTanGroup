using System.Text.Json;
using SkiaSharp;
using NhatTanHRM.Models;
using Microsoft.AspNetCore.Mvc;

namespace NhatTanHRM.Services;

public sealed record EmployeeChangeFile(string Name, string Path, string ContentType, bool Image, bool Exists);

public sealed class EmployeeChangeFiles(IWebHostEnvironment environment)
{
    private static readonly string[] Images=[".jpg",".jpeg",".png",".webp"];
    private static readonly string[] Documents=[".pdf",".jpg",".jpeg",".png",".doc",".docx",".xls",".xlsx"];
    private string WebRoot=>environment.WebRootPath??System.IO.Path.Combine(environment.ContentRootPath,"wwwroot");
    public static bool IsAvatar(string key)=>key is "AvatarPath" or "Profile.AvatarPath";
    public static bool SafeLeaf(string value)=>!string.IsNullOrWhiteSpace(value)&&value is not "." and not ".."&&value.IndexOfAny(['/', '\\', ':'])<0&&value.All(c=>!char.IsControl(c));
    public static void Validate(IFormFile file,bool avatar)
    {
        var name=System.IO.Path.GetFileName(file.FileName.Replace('\\','/'));
        var extension=System.IO.Path.GetExtension(name).ToLowerInvariant();
        if(!SafeLeaf(name)||name.Length>255||file.Length is <=0 or >5*1024*1024||!(avatar?Images:Documents).Contains(extension))
            throw new RequestRuleException(avatar?"Ảnh đại diện phải là JPG, JPEG, PNG hoặc WEBP, tối đa 5 MB.":"Tài liệu phải là PDF, ảnh JPG/PNG, Word hoặc Excel, tối đa 5 MB mỗi tệp.");
    }
    public async Task<string> SaveAsync(IFormFile file,int employeeId,bool avatar,List<string> created,CancellationToken ct,bool pending=true)
    {
        Validate(file,avatar);
        var name=Guid.NewGuid().ToString("N")+System.IO.Path.GetExtension(file.FileName).ToLowerInvariant();
        var relative=pending?$"/uploads/pending-employee-documents/{employeeId}/{name}":$"/uploads/employees/{name}";
        var path=System.IO.Path.Combine(WebRoot,relative.TrimStart('/'));
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        await using(var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
        {
            created.Add(path);
            await using var input=file.OpenReadStream();
            var buffer=new byte[81920];long size=0;int read;
            while((read=await input.ReadAsync(buffer,ct))>0)
            {
                size+=read;
                if(size>file.Length||size>5*1024*1024)throw new RequestRuleException("Dung lượng tệp vượt giới hạn.");
                await output.WriteAsync(buffer.AsMemory(0,read),ct);
            }
            if(size!=file.Length)throw new RequestRuleException("Dung lượng tệp không khớp.");
        }
        var extension=System.IO.Path.GetExtension(name);
        if(Images.Contains(extension))
        {
            using var codec=SKCodec.Create(path);
            if(codec is null||codec.Info.Width<=0||codec.Info.Height<=0||(long)codec.Info.Width*codec.Info.Height>24000000||
                codec.EncodedFormat is not (SKEncodedImageFormat.Png or SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Webp))
                throw new RequestRuleException("Ảnh không hợp lệ hoặc vượt 24 triệu điểm ảnh.");
            var expected=extension==".png"?SKEncodedImageFormat.Png:extension==".webp"?SKEncodedImageFormat.Webp:SKEncodedImageFormat.Jpeg;
            if(codec.EncodedFormat!=expected)throw new RequestRuleException("Nội dung ảnh không khớp định dạng tệp.");
            using var decoded=new SKBitmap(new SKImageInfo(codec.Info.Width,codec.Info.Height,SKColorType.Rgba8888,SKAlphaType.Premul));
            if(codec.GetPixels(decoded.Info,decoded.GetPixels())!=SKCodecResult.Success)throw new RequestRuleException("Ảnh bị hỏng. Vui lòng chọn lại.");
        }
        else CompanyDocumentStorage.ValidateContent(path,extension);
        return relative;
    }
    public EmployeeChangeFile? Describe(EmployeeChangeRequest request,EmployeeChangeRequestDetail detail,bool previous)
    {
        try
        {
            using var json=JsonDocument.Parse((previous?detail.OldValue:detail.NewValue)??"null");
            string? relative,name;
            if(IsAvatar(detail.FieldKey)&&json.RootElement.ValueKind==JsonValueKind.String)
            {relative=json.RootElement.GetString();name="Ảnh đại diện";}
            else if(detail.FieldKey=="Document.Add"&&json.RootElement.ValueKind==JsonValueKind.Object)
            {
                string? Get(string key)=>json.RootElement.EnumerateObject().FirstOrDefault(p=>p.Name.Equals(key,StringComparison.OrdinalIgnoreCase)).Value is {ValueKind:JsonValueKind.String} value?value.GetString():null;
                relative=Get("FilePath");name=Get("FileName");
            }
            else return null;
            if(string.IsNullOrWhiteSpace(relative)||relative.Contains('\\')||relative.Split('/').Any(s=>s is "." or ".."))return null;
            var pending=$"/uploads/pending-employee-documents/{request.EmployeeID}/";
            string physical;
            if(relative.StartsWith("/Employee/RecruitmentFile/",StringComparison.Ordinal)&&IsAvatar(detail.FieldKey))
            {
                var leaf=relative["/Employee/RecruitmentFile/".Length..].Split('?')[0];
                if(!SafeLeaf(leaf))return null;
                physical=System.IO.Path.Combine(environment.ContentRootPath,"PrivateUploads","Recruitment",leaf);
            }
            else
            {
                if(!relative.StartsWith(pending,StringComparison.Ordinal)&&!relative.StartsWith("/uploads/employees/",StringComparison.Ordinal)&&!relative.StartsWith("/uploads/employee-documents/",StringComparison.Ordinal))return null;
                physical=System.IO.Path.Combine(WebRoot,relative.TrimStart('/'));
                if(!File.Exists(physical)&&request.Status=="Approved"&&relative.StartsWith(pending,StringComparison.Ordinal))
                    physical=IsAvatar(detail.FieldKey)?System.IO.Path.Combine(WebRoot,"uploads","employees",System.IO.Path.GetFileName(relative))
                        :System.IO.Path.Combine(WebRoot,"uploads","employee-documents",request.EmployeeID.ToString(),System.IO.Path.GetFileName(relative));
            }
            var ext=System.IO.Path.GetExtension(physical).ToLowerInvariant();
            if(!Images.Contains(ext)&&!Documents.Contains(ext))return null;
            var mime=ext switch {".png"=>"image/png",".webp"=>"image/webp",".jpg" or ".jpeg"=>"image/jpeg",".pdf"=>"application/pdf",_=>"application/octet-stream"};
            return new(string.IsNullOrWhiteSpace(name)?System.IO.Path.GetFileName(physical):name,physical,mime,Images.Contains(ext),File.Exists(physical));
        }
        catch(JsonException){return null;}
    }
    public string ApproveAvatar(EmployeeChangeRequest request,EmployeeChangeRequestDetail detail,List<(string Source,string Destination)> moved)
    {
        var relative=JsonSerializer.Deserialize<string>(detail.NewValue??"null");
        var prefix=$"/uploads/pending-employee-documents/{request.EmployeeID}/";
        if(relative is null||!relative.StartsWith(prefix,StringComparison.Ordinal)||!SafeLeaf(relative[prefix.Length..])||!Images.Contains(System.IO.Path.GetExtension(relative).ToLowerInvariant()))
            throw new RequestRuleException("Đường dẫn ảnh chờ duyệt không hợp lệ.");
        var source=System.IO.Path.Combine(WebRoot,relative.TrimStart('/'));
        var name=System.IO.Path.GetFileName(relative);
        var destination=System.IO.Path.Combine(WebRoot,"uploads","employees",name);
        if(!File.Exists(source))throw new RequestRuleException("Không tìm thấy ảnh chờ duyệt. Vui lòng kiểm tra lại tệp của yêu cầu.");
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(destination)!);
        File.Move(source,destination);
        moved.Add((source,destination));
        return "/uploads/employees/"+name;
    }
    public IActionResult Result(Controller controller,EmployeeChangeRequest request,int detailId,bool previous,bool preview)
    {
        var detail=request.Details.SingleOrDefault(d=>d.DetailID==detailId);
        if(detail is null)return controller.NotFound();
        var file=Describe(request,detail,previous);
        if(file is not {Exists:true})return controller.NotFound("Không tìm thấy tệp của yêu cầu.");
        controller.Response.Headers.CacheControl="private, no-store";
        controller.Response.Headers["X-Content-Type-Options"]="nosniff";
        var name=System.IO.Path.GetFileName(file.Name.Replace('\\','/'));
        if(IsAvatar(detail.FieldKey))name="anh-dai-dien"+System.IO.Path.GetExtension(file.Path);
        return new PhysicalFileResult(file.Path,file.ContentType) {FileDownloadName=preview&&file.Image?"":name};
    }
}
