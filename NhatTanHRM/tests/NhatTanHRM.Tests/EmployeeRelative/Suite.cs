using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.AuthorizationV2;
using NhatTanHRM.Models.Validation;
using NhatTanHRM.Services.AuthorizationV2;

namespace NhatTanHRM.Tests.EmployeeRelative;

internal static class Suite
{
    public static async Task RunAsync(string[] args)
    {


var count=0;
foreach(var (input,expected) in new (string?,string?)[] { (null,null),("",null),("  ",null),("1980","1980"),(" 1980 ","1980"),("3/2/2001","03/02/2001"),("29/02/2000","29/02/2000") })
{
    Check(PartialBirthDateAttribute.TryNormalize(input,out var actual)&&actual==expected,"Accepted partial/full birthday");
    count++;
}
foreach(var input in new[] {"197","0000","9999","02/2001","31/04/2001","29/02/1900","31/02/2020","abc"})
{
    Check(!PartialBirthDateAttribute.TryNormalize(input,out _),"Rejected incomplete/invalid birthday");
    count++;
}
var relative=new EmployeeEmergencyContact{FullName="Người thân mô phỏng",Relationship="Mẹ",DateOfBirth="1980",PhoneNumber=null};
Check(Validator.TryValidateObject(relative,new(relative),[],true),"Phone is optional with a birth year");
Check(JsonSerializer.Deserialize<EmployeeEmergencyContact>(JsonSerializer.Serialize(relative))?.DateOfBirth=="1980","Year-only date survives JSON");
relative.DateOfBirth="31/02/1980";
Check(!Validator.TryValidateObject(relative,new(relative),[],true),"Contact model rejects invalid calendar date");
Console.WriteLine($"PASS: {count+3} offline relative validation checks; no SQL connection.");
if(!args.Contains("--serve"))return;

// Browser checks only: synthetic values in RAM. Never accesses SQL or a worker.
var builder=WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls("http://localhost:5088");
builder.Services.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
var memory="relative-ui-"+Guid.NewGuid();
builder.Services.AddDbContext<ApplicationDbContext>(o=>o.UseInMemoryDatabase(memory));
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<IAuthorizationStoreV2,PreviewAuthorization>();
builder.Services.AddScoped<AuthorizationEngineV2>();
builder.Services.AddControllersWithViews().AddApplicationPart(typeof(NhatTanHRM.Controllers.EmployeeController).Assembly);
var app=builder.Build();
using(var scope=app.Services.CreateScope())
{
    var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    db.Branches.Add(new(){BranchId=1,BranchCode="RAM01",BranchName="Chi nhánh mô phỏng",SortOrder=1});
    db.SaveChanges();
}
app.UseStaticFiles(new StaticFileOptions{FileProvider=new PhysicalFileProvider(Path.GetFullPath("src/NhatTanHRM.Web/wwwroot"))});
app.Use(async(context,next)=>{context.User=new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier,"relative-preview")],"RAM"));await next();});
app.MapControllers();
app.MapControllerRoute("default","{controller}/{action}/{id?}");
app.MapGet("/",()=>Results.Content("""
<!doctype html><html lang="vi"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><link rel="stylesheet" href="/lib/bootstrap/dist/css/bootstrap.min.css"><style>body{font-family:Arial}main{margin:24px}td:last-child{width:1%}</style></head><body><main><form id="relatives"></form><section id="branches" class="mt-4"></section><pre id="result"></pre></main><script src="/js/ui-lifecycle.js"></script><script src="/js/employee-emergency-contact.js"></script><script>Promise.all([fetch('/Preview/Form').then(r=>{if(!r.ok)throw Error('Form '+r.status);return r.text();}).then(h=>{document.getElementById('relatives').innerHTML=h;AppForms.mount(document.getElementById('relatives'));}),fetch('/Preview/Branches').then(r=>{if(!r.ok)throw Error('Branches '+r.status);return r.text();}).then(h=>document.getElementById('branches').innerHTML=h)]).then(async()=>{
document.body.dataset.ready='true';
if(!location.search.includes('check=1'))return;
const check=(value,message)=>{if(!value)throw Error(message);};
const form=document.getElementById('relatives');
document.getElementById('addEmergencyContact').click();
let rows=form.querySelectorAll('.emergency-contact-item');
check(rows.length===2,'Add relative');
check(rows[1].querySelector('[data-name="FullName"]').value==='','Blank template');
rows[1].querySelector('[data-name="FullName"]').value='Người thân thứ hai';
rows[1].querySelector('[data-name="Relationship"]').value='Con';
rows[0].querySelector('.remove-emergency-contact').click();
const input=name=>form.querySelector('[data-name="'+name+'"]');
check(input('EmergencyContactID').name==='EmergencyContacts[0].EmergencyContactID','Reindex hidden ID');
check(form.querySelector('[data-label-for="DateOfBirth"]').htmlFor===input('DateOfBirth').id,'Accessible reindexed label');
check(!input('PhoneNumber').required&&!input('PhoneNumber').hasAttribute('data-val-required'),'Optional phone');
for(const value of ['2001','29/02/2000','']){
input('DateOfBirth').value=value;
const response=await fetch('/Preview/Save',{method:'POST',body:new URLSearchParams(new FormData(form))});
const data=await response.json();
check(data.valid&&data.count===1&&data.rows[0].dateOfBirth===(value||null),'POST accepts birthday '+value+': '+JSON.stringify(data));
}
input('DateOfBirth').value='31/02/2000';
let response=await fetch('/Preview/Save',{method:'POST',body:new URLSearchParams(new FormData(form))});
check(!(await response.json()).valid,'POST rejects impossible date');
input('DateOfBirth').value='2001';
const links=[...document.querySelectorAll('#branches tbody td:last-child a')];
check(links.length===3,'Three branch action buttons');
check(Math.max(...links.map(a=>a.getBoundingClientRect().top))-Math.min(...links.map(a=>a.getBoundingClientRect().top))<2,'Branch actions on one line');
check(!document.querySelector('#branches tbody td:nth-child(3) .btn'),'No action button in branch name');
document.getElementById('result').textContent='PASS: browser add/remove/reindex; optional phone; year/full/blank birthday POST; invalid calendar date rejected; branch view/edit/delete in one row.';
}).catch(error=>{document.getElementById('result').textContent='FAIL: '+error.message;document.body.dataset.failed='true';});</script></body></html>
""","text/html"));
await app.RunAsync();

static void Check(bool valid,string message){if(!valid)throw new InvalidOperationException(message);}


    }
}

public sealed class PreviewController:Controller
{
    [HttpGet]public IActionResult Form()=>PartialView("~/Views/Shared/_EmployeeRelativesForm.cshtml",new List<EmployeeEmergencyContact>{new(){EmergencyContactID=42,EmployeeID=123,FullName="Người thân mô phỏng",Relationship="Mẹ",DateOfBirth="1980"}});
    [HttpPost]public IActionResult Save(List<EmployeeEmergencyContact> emergencyContacts)=>Json(new{Valid=ModelState.IsValid,Errors=ModelState.Values.SelectMany(v=>v.Errors).Select(e=>e.ErrorMessage),Count=emergencyContacts.Count,Rows=emergencyContacts.Select(c=>new{c.FullName,c.Relationship,c.PhoneNumber,c.DateOfBirth})});
    [HttpGet]public IActionResult Branches()
    {
        ViewContextFix();
        return PartialView("~/Views/Branch/Index.cshtml",new List<Branch>{new(){BranchId=1,BranchCode="RAM01",BranchName="Chi nhánh mô phỏng",Address="Địa chỉ mô phỏng đủ dài để kiểm tra bố cục bảng",SortOrder=1}});
    }
    private void ViewContextFix()=>RouteData.Values["controller"]="Branch";
}
public sealed class PreviewAuthorization:IAuthorizationStoreV2
{
    public Task<AuthorizationStateV2?> LoadAsync(string user,CancellationToken ct=default)
    {
        var permissions=PermissionCatalogV2.All.ToDictionary(p=>p.Code,p=>new PermissionStateV2(p.Code,p.Category,true,false,p.Dependencies));
        return Task.FromResult<AuthorizationStateV2?>(new(new(user,true,null,1,true,false,null,true,null,null),new(DataScopeV2.All,null,null,null,new HashSet<int>()),permissions,permissions.Keys.ToHashSet(),new HashSet<string>(),new Dictionary<string,OverrideEffectV2>(),1));
    }
}
