using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
using NhatTanHRM.Controllers;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;
using NhatTanHRM.Services.AuthorizationV2;
using NhatTanHRM.Services.AuthorizationV2.Endpoints;
using SkiaSharp;

namespace NhatTanHRM.Tests.AuthorizationV2;

internal static class ProfileChangeFilesChecks
{
    public static async Task RunAsync(Action<string,bool> check)
    {
        var root=Path.Combine(Path.GetTempPath(),"hrm-profile-files-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var env=new Hosting {ContentRootPath=root,WebRootPath=Path.Combine(root,"wwwroot")};
            var config=new ConfigurationBuilder().Build();
            await using var db=new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase("profile-files-"+Guid.NewGuid()).Options,new HttpContextAccessor());
            using var metadata=db.SuspendAuthorizationScopeV2();
            var employee=new Employee {EmployeeID=42,EmployeeCode="RAM42",LastName="Nhân viên",FirstName="Mẫu",Gender=true,BranchID=7,Profile=new EmployeeProfile {EmployeeID=42,AvatarPath="/uploads/employees/old.png"}};
            db.Employees.Add(employee);
            db.Users.AddRange(new ApplicationUser {Id="owner",UserName="owner",EmployeeID=42},new ApplicationUser {Id="other",UserName="other",EmployeeID=43});
            await db.SaveChangesAsync();
            var services=new ServiceCollection().AddLogging();
            services.AddSingleton(db);
            services.AddIdentityCore<ApplicationUser>().AddEntityFrameworkStores<ApplicationDbContext>();
            using var provider=services.BuildServiceProvider();
            var users=provider.GetRequiredService<UserManager<ApplicationUser>>();
            var addresses=new AdministrativeAddressService(root,NullLogger<AdministrativeAddressService>.Instance);
            var persistence=new AdministrativeAddressPersistence(addresses);
            byte[] png;
            using(var bitmap=new SKBitmap(160,160))
            {bitmap.Erase(SKColors.LightBlue);using var image=SKImage.FromBitmap(bitmap);using var data=image.Encode(SKEncodedImageFormat.Png,100);png=data.ToArray();}
            var oldPath=Path.Combine(env.WebRootPath,"uploads","employees","old.png");
            Directory.CreateDirectory(Path.GetDirectoryName(oldPath)!);await File.WriteAllBytesAsync(oldPath,png);
            IFormFile Upload(string name,byte[] data)=>new FormFile(new MemoryStream(data),0,data.Length,"File",name){Headers=new HeaderDictionary()};
            MyProfileController Controller(string actor="owner")
            {
                var http=new DefaultHttpContext {User=new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier,actor)],"test"))};
                http.Request.Method="POST";
                return new(db,users,env,config,null!,persistence) {ControllerContext=new ControllerContext {HttpContext=http},TempData=new TempDataDictionary(http,new TempStore())};
            }
            EmployeeChangeRequestViewModel Model()=>new(){Employee=new Employee {LastName=employee.LastName,FirstName=employee.FirstName,Gender=employee.Gender},Profile=new EmployeeProfile {AvatarPath="/uploads/employees/untrusted-client.png"}};
            var direct=Controller();
            var directResult=await direct.UpdateAvatar(Upload("Ảnh đại diện.PNG",png),default);
            check("Profile uploads: employee changes their avatar immediately without creating a request",directResult is RedirectToActionResult&&employee.Profile.AvatarPath!="/uploads/employees/old.png"&&!await db.EmployeeChangeRequests.AnyAsync());
            check("Profile uploads: direct avatar change preserves the previous image and existing audit",File.Exists(oldPath)&&await db.AuditLogs.AnyAsync(a=>a.EntityName=="EmployeeProfile"&&a.Action=="Update"));
            var directAvatar=employee.Profile.AvatarPath;
            var mobileController=Controller();
            mobileController.Request.Headers.Accept="application/json";
            var mobileResult=await mobileController.UpdateAvatar(Upload("phone.jpg",png),default);
            check("Profile uploads: JSON upload reports image format errors without redirecting away from the modal",mobileResult is BadRequestObjectResult&&employee.Profile.AvatarPath==directAvatar);
            mobileResult=await mobileController.UpdateAvatar(Upload("phone.png",png),default);
            check("Profile uploads: JSON upload returns the new URL after saving the authenticated employee's avatar",mobileResult is OkObjectResult ok&&JsonSerializer.Serialize(ok.Value).Contains(employee.Profile.AvatarPath!)&&employee.Profile.AvatarPath!=directAvatar);
            directAvatar=employee.Profile.AvatarPath;
            var model=Model();
            model.NewDocuments=[new(){DocumentName="Hồ sơ",DocumentType="PDF",File=Upload("C:\\fakepath\\Hồ sơ.PDF",Encoding.UTF8.GetBytes("%PDF-1.4\nprofile check"))}];
            var controller=Controller();var submitted=await controller.RequestChange(model);
            check("Profile uploads: documents still require review and do not change the current avatar",submitted is RedirectToActionResult&&employee.Profile.AvatarPath==directAvatar&&!employee.Documents.Any());
            var request=await db.EmployeeChangeRequests.Include(r=>r.Details).SingleAsync();
            var document=request.Details.Single(d=>d.FieldKey=="Document.Add");
            var files=new EmployeeChangeFiles(env);
            var legacyImage=await files.SaveAsync(Upload("Ảnh đã gửi trước đây.PNG",png),42,true,[],default);
            var avatar=new EmployeeChangeRequestDetail {DetailID=1000,FieldKey="Profile.AvatarPath",OldValue=JsonSerializer.Serialize(directAvatar),NewValue=JsonSerializer.Serialize(legacyImage)};
            db.EmployeeChangeRequestDetails.Add(avatar);
            request.Details.Add(avatar);await db.SaveChangesAsync();
            check("Profile uploads: previously submitted avatar requests remain readable",files.Describe(request,avatar,false) is {Image:true,Exists:true});
            check("Profile uploads: document metadata retains a portable original filename",files.Describe(request,document,false) is {Name:"Hồ sơ.PDF",Exists:true});
            check("Profile uploads: owning employee can preview pending image",await controller.RequestFile(request.RequestID,avatar.DetailID,preview:true) is PhysicalFileResult {ContentType:"image/png",FileDownloadName:""});
            check("Profile uploads: another employee cannot request the image by known IDs",await Controller("other").RequestFile(request.RequestID,avatar.DetailID,preview:true) is NotFoundResult);
            check("Profile uploads: detail IDs cannot escape their parent request",await controller.RequestFile(request.RequestID,avatar.DetailID+1000) is NotFoundResult);
            var moved=new List<(string Source,string Destination)>();
            await new EmployeeChangeRequestFinalApprovalService(db,env,persistence,addresses,null!).ApplyAsync(request,moved);
            request.Status="Approved";await db.SaveChangesAsync();
            check("Profile uploads: final approval moves both files and applies the profile image",moved.Count==2&&employee.Profile.AvatarPath!.StartsWith("/uploads/employees/")&&File.Exists(Path.Combine(env.WebRootPath,employee.Profile.AvatarPath.TrimStart('/')))&&employee.Documents.Count==1);
            check("Profile uploads: details remain readable after approval despite pending paths in historical JSON",files.Describe(request,avatar,false) is {Exists:true}&&files.Describe(request,document,false) is {Exists:true}&&files.Describe(request,avatar,true) is {Exists:true});
            check("Profile uploads: previous image and request snapshots remain intact",File.Exists(oldPath)&&JsonSerializer.Deserialize<string>(avatar.NewValue!)!.StartsWith("/uploads/pending-employee-documents/"));
            var count=Directory.GetFiles(root,"*",SearchOption.AllDirectories).Length;
            var broken=Model();broken.NewDocuments=[new(){DocumentName="Ảnh lỗi",DocumentType="Ảnh",File=Upload("Giả.PNG",Encoding.UTF8.GetBytes("not an image"))}];
            var invalidController=Controller();
            check("Profile uploads: invalid image returns the editable form with a clear error",await invalidController.RequestChange(broken) is ViewResult&&!invalidController.ModelState.IsValid);
            check("Profile uploads: failed upload removes partial files and creates no new request",Directory.GetFiles(root,"*",SearchOption.AllDirectories).Length==count&&await db.EmployeeChangeRequests.CountAsync()==1);
            var failedAvatar=Controller();
            await failedAvatar.UpdateAvatar(Upload("Ảnh mới.PNG",Encoding.UTF8.GetBytes("not an image")),default);
            check("Profile uploads: invalid direct avatar creates no request and leaves no temporary file",failedAvatar.TempData.ContainsKey("Error")&&await db.EmployeeChangeRequests.CountAsync()==1&&Directory.GetFiles(root,"*",SearchOption.AllDirectories).Length==count);
            check("Profile uploads: account without linked employee cannot modify another avatar",await Controller("other").UpdateAvatar(Upload("Ảnh.PNG",png),default) is NotFoundResult);
            foreach(var name in new[]{"MyProfile","EmployeeChangeRequests"})
            {
                var entry=EndpointRegistryV2.Find(name,"RequestFile","GET");
                check("Profile uploads: explicit existing authorization policy for "+name,entry is not null&&EndpointRegistryV2.Template(entry)?.Operation==(name=="MyProfile"?"RequestDetails":"Details"));
            }
            var forged=new EmployeeChangeRequestDetail {FieldKey="Document.Add",NewValue=JsonSerializer.Serialize(new {FileName="secret.pdf",FilePath="/uploads/employee-documents/../../../../etc/secret.pdf"})};
            check("Profile uploads: stored metadata cannot traverse outside upload directories",files.Describe(request,forged,false) is null);
            var currentAvatar=employee.Profile.AvatarPath!;
            check("Profile uploads: another account cannot remove the owner's avatar",await Controller("other").RemoveAvatar(default) is NotFoundResult&&employee.Profile.AvatarPath==currentAvatar);
            var removed=await Controller().RemoveAvatar(default);
            check("Profile uploads: employee removes their own avatar immediately",removed is RedirectToActionResult&&employee.Profile.AvatarPath is null&&await db.EmployeeChangeRequests.CountAsync()==1);
            check("Profile uploads: removal preserves files referenced by history and approval details",File.Exists(Path.Combine(env.WebRootPath,currentAvatar.TrimStart('/')))&&files.Describe(request,avatar,false) is {Exists:true});
            var removeEndpoint=EndpointRegistryV2.Find("MyProfile","RemoveAvatar","POST");
            check("Profile uploads: avatar removal has existing self authorization and anti-forgery",removeEndpoint is not null&&EndpointRegistryV2.Template(removeEndpoint)?.Operation=="RequestChange"&&typeof(MyProfileController).GetMethod("RemoveAvatar")!.IsDefined(typeof(ValidateAntiForgeryTokenAttribute),false));
        }
        finally {Directory.Delete(root,true);}
    }
    private sealed class TempStore:ITempDataProvider
    {public IDictionary<string,object> LoadTempData(HttpContext context)=>new Dictionary<string,object>();public void SaveTempData(HttpContext context,IDictionary<string,object> values){} }
    private sealed class Hosting:IWebHostEnvironment
    {public string ApplicationName {get;set;}="ProfileChangeTests";public string EnvironmentName {get;set;}="Test";public string ContentRootPath {get;set;}="";public string WebRootPath {get;set;}="";public IFileProvider ContentRootFileProvider {get;set;}=new NullFileProvider();public IFileProvider WebRootFileProvider {get;set;}=new NullFileProvider();}
}
