using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.AuthorizationV2;
using NhatTanHRM.Services.AuthorizationV2;

namespace NhatTanHRM.Tests.AuthorizationV2;

internal static class RuntimeUploadChecks
{
    public static async Task RunAsync(Action<string,bool> check)
    {
        var root=Path.Combine(Path.GetTempPath(),"hrm-runtime-upload-"+Guid.NewGuid().ToString("N"));
        var web=Path.Combine(root,"wwwroot");Directory.CreateDirectory(web);
        try
        {
            var builder=WebApplication.CreateBuilder(new WebApplicationOptions {ContentRootPath=root,WebRootPath=web,EnvironmentName="Test"});
            builder.Logging.ClearProviders();
            builder.Services.AddHttpContextAccessor();
            builder.Services.AddControllers();
            var database="runtime-upload-"+Guid.NewGuid();
            builder.Services.AddDbContext<ApplicationDbContext>(o=>o.UseInMemoryDatabase(database));
            builder.Services.AddSingleton<IAuthorizationStoreV2,Store>();
            await using var app=builder.Build();
            app.Use(async (http,next)=>{
                var actor=http.Request.Headers["X-Upload-Test-Actor"].ToString();
                if(actor is "owner" or "other")http.User=new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier,actor)],"test"));
                await next(http);
            });
            app.UseMiddleware<AuthorizationUploadBoundaryV2>();
            app.MapGet("/",()=>"Isolated runtime upload check");
            app.Urls.Add("http://127.0.0.1:0");
            await app.StartAsync();
            var url=app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
            var relative="/uploads/employees/created-after-start.png";
            var path=Path.Combine(web,relative.TrimStart('/'));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var bytes=new byte[]{137,80,78,71,13,10,26,10,1,2,3,4};
            await File.WriteAllBytesAsync(path,bytes);
            await File.WriteAllTextAsync(Path.Combine(web,"unlisted-secret.txt"),"not an upload");
            using(var scope=app.Services.CreateScope())
            {
                var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                using var metadata=db.SuspendAuthorizationScopeV2();
                db.Employees.Add(new Employee {EmployeeID=42,EmployeeCode="RAM42",FirstName="Owner",BranchID=7,
                    Profile=new EmployeeProfile {EmployeeID=42,AvatarPath=relative}});
                await db.SaveChangesAsync();
            }
            using var client=new HttpClient {BaseAddress=new Uri(url)};
            check("Runtime uploads: guest cannot read a newly created photo",(await client.GetAsync(relative)).StatusCode==HttpStatusCode.Unauthorized);
            client.DefaultRequestHeaders.Add("X-Upload-Test-Actor","owner");
            using(var response=await client.GetAsync(relative))
            {
                check("Runtime uploads: owner receives bytes created after application startup",response.StatusCode==HttpStatusCode.OK&&(await response.Content.ReadAsByteArrayAsync()).SequenceEqual(bytes));
                check("Runtime uploads: dynamic image keeps MIME, private cache policy and nosniff",response.Content.Headers.ContentType?.MediaType=="image/png"&&response.Headers.CacheControl?.NoStore==true&&response.Headers.GetValues("X-Content-Type-Options").Single()=="nosniff");
            }
            client.DefaultRequestHeaders.Remove("X-Upload-Test-Actor");client.DefaultRequestHeaders.Add("X-Upload-Test-Actor","other");
            check("Runtime uploads: another employee cannot read a known photo URL",(await client.GetAsync(relative)).StatusCode==HttpStatusCode.NotFound);
            client.DefaultRequestHeaders.Remove("X-Upload-Test-Actor");client.DefaultRequestHeaders.Add("X-Upload-Test-Actor","owner");
            check("Runtime uploads: unknown files and non-upload paths are not exposed",(await client.GetAsync("/uploads/employees/unknown.png")).StatusCode==HttpStatusCode.NotFound&&(await client.GetAsync("/unlisted-secret.txt")).StatusCode==HttpStatusCode.NotFound);
            await app.StopAsync();
        }
        finally {Directory.Delete(root,true);}
    }
    private sealed class Store:IAuthorizationStoreV2
    {
        public Task<AuthorizationStateV2?> LoadAsync(string userId,CancellationToken ct=default)
        {
            var id=userId=="owner"?42:43;
            return Task.FromResult<AuthorizationStateV2?>(new(new(userId,true,null,1,true,false,id,true,7,null),new(DataScopeV2.Self,id,7,null,new HashSet<int>()),
                PermissionCatalogV2.All.ToDictionary(p=>p.Code,p=>new PermissionStateV2(p.Code,p.Category,true,false,p.Dependencies)),
                new HashSet<string>{"PersonalProfile.View"},new HashSet<string>(),new Dictionary<string,OverrideEffectV2>(),1));
        }
    }
}
