using System.Reflection;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
using NhatTanHRM.Controllers;
using NhatTanHRM.Data;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;
using NhatTanHRM.Services.Biometrics;
using SkiaSharp;

namespace NhatTanHRM.Tests.AuthorizationV2;

internal static class LinuxUploadChecks
{
    public static async Task RunAsync(string parent)
    {
        if (!OperatingSystem.IsLinux()) throw new InvalidOperationException("Run on Linux.");
        var root=Path.Combine(Path.GetFullPath(parent),".hrm-upload-check-"+Guid.NewGuid().ToString("N"));
        if (Directory.Exists(root)) throw new InvalidOperationException("Scratch already exists.");
        Directory.CreateDirectory(root);
        var cwd=Directory.GetCurrentDirectory();
        var count=0;
        void Check(bool passed,string name) {if(!passed)throw new Exception(name);Console.WriteLine("PASS "+name);count++;}
        try
        {
            Directory.SetCurrentDirectory(root);
            var env=new Environment {ContentRootPath=root,WebRootPath=Path.Combine(root,"wwwroot")};
            Directory.CreateDirectory(env.WebRootPath);
            var config=new ConfigurationBuilder().Build();
            await using var db=new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase("linux-upload-"+Guid.NewGuid()).Options,new HttpContextAccessor());
            using var scope=db.SuspendAuthorizationScopeV2();
            byte[] png;
            using(var bitmap=new SKBitmap(160,160))
            {
                bitmap.Erase(SKColors.LightBlue);
                using var image=SKImage.FromBitmap(bitmap);
                using var data=image.Encode(SKEncodedImageFormat.Png,100);
                png=data.ToArray();
            }
            var pdf=Encoding.UTF8.GetBytes("%PDF-1.4\nLinux isolated upload check\n%%EOF");
            IFormFile File(string name,byte[] bytes)=>new FormFile(new MemoryStream(bytes),0,bytes.Length,"file",name){Headers=new HeaderDictionary()};
            async Task<T> Invoke<T>(object target,string method,params object?[] args)=>await (Task<T>)target.GetType().GetMethod(method,BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(target,args)!;
            var employees=new EmployeeController(db,null!,null!);
            var avatar=await Invoke<string>(employees,"UploadAvatar",File("Ảnh đại diện.PNG",png));
            Check(avatar.StartsWith("/uploads/employees/")&&System.IO.File.ReadAllBytes(Path.Combine(env.WebRootPath,avatar[1..])).SequenceEqual(png),"employee avatar uppercase extension upload/read on Linux");
            var documents=new List<EmployeeDocumentUploadViewModel>{new(){DocumentName="Hồ sơ mẫu",DocumentType="PDF",File=File("Hồ sơ tiếng Việt.PDF",pdf)}};
            await (Task)employees.GetType().GetMethod("SaveNewDocuments",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(employees,[documents,42])!;
            var employeeDocument=db.EmployeeDocuments.Local.Single();
            Check(employeeDocument.FilePath.StartsWith("/uploads/employee-documents/")&&System.IO.File.Exists(Path.Combine(env.WebRootPath,employeeDocument.FilePath[1..])),"employee document upload stores portable URL and Linux path");
            var contracts=new EmployeeContractController(db,env);
            var contract=await Invoke<string>(contracts,"UploadContractFile",File("Hợp đồng.PDF",pdf));
            Check(System.IO.File.ReadAllBytes(Path.Combine(root,"PrivateUploads","Contracts",contract)).SequenceEqual(pdf),"contract private upload/read on Linux");
            var candidates=new CandidateApplicantsController(db,env,null!,null!);
            var candidate=await Invoke<string>(candidates,"StoreFile",File("Ứng viên.PNG",png),"Candidates");
            Check(System.IO.File.Exists(Path.Combine(root,"PrivateUploads","Candidates",candidate)),"candidate private image upload on Linux");
            var storage=new CompanyDocumentStorage(env,config,NullLogger<CompanyDocumentStorage>.Instance);
            foreach(var sample in new[]{("C:\\fakepath\\Tài liệu.PDF",pdf),("Ảnh.PNG",png),("Ghi chú.TXT",Encoding.UTF8.GetBytes("Nội dung tiếng Việt"))})
            {
                var stored=await storage.Save(File(sample.Item1,sample.Item2),default);
                await using var input=storage.Open(stored.StoredName)!;
                using var copy=new MemoryStream();await input.CopyToAsync(copy);
                Check(copy.ToArray().SequenceEqual(sample.Item2)&&!stored.FileName.Contains('\\'),"company document upload/read: "+Path.GetExtension(sample.Item1));
            }
            var attachments=new WorkRequestAttachmentService(env,config,NullLogger<WorkRequestAttachmentService>.Instance);
            var evidence=await attachments.SaveAsync([File("C:\\fakepath\\Minh chứng.PDF",pdf)],"isolated-check");
            Check(evidence.Count==1&&!evidence[0].FileName.Contains('\\')&&Directory.GetFiles(Path.Combine(root,"App_Data","WorkRequestAttachments"),"*",SearchOption.AllDirectories).Length==1,"request attachment upload with Windows browser filename on Linux");
            var face=await FaceImageUpload.Read(File("Khuôn mặt.PNG",png),default);
            Check(face.Length>3&&face[0]==255&&face[1]==216,"Skia native face image normalization produces JPEG on Linux");
            var invalidRejected=false;
            try {await storage.Save(File("Giả.PNG",pdf),default);}catch(RequestRuleException){invalidRejected=true;}
            Check(invalidRejected,"mismatched file content rejected on Linux");
            Check(!System.IO.File.Exists(Path.Combine(root,"privateuploads","Contracts",contract)),"Linux case-sensitive paths are exercised");
            Check(!db.ChangeTracker.Entries().Any(e=>e.State==EntityState.Modified),"no persisted database records are modified");
            await CompanyDocumentChecks.RunAsync((name,passed)=>Check(passed,name));
            Console.WriteLine($"PASS {count} Linux upload checks; isolated files and in-memory data only.");
        }
        finally
        {
            Directory.SetCurrentDirectory(cwd);
            Directory.Delete(root,true);
            Console.WriteLine("SCRATCH_REMOVED");
        }
    }
    private sealed class Environment:IWebHostEnvironment
    {
        public string ApplicationName {get;set;}="LinuxUploadChecks";
        public string EnvironmentName {get;set;}="Test";
        public string ContentRootPath {get;set;}="";
        public string WebRootPath {get;set;}="";
        public IFileProvider ContentRootFileProvider {get;set;}=new NullFileProvider();
        public IFileProvider WebRootFileProvider {get;set;}=new NullFileProvider();
    }
}
