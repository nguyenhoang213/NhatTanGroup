using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanAccounting.Data;
using NhatTanAccounting.Integrations;
using NhatTanAccounting.Services;
namespace NhatTanAccounting.Controllers;
[Authorize]
public class IntegrationsController(AccountingDbContext db,AccessService access,IntegrationService integration) : Controller
{
    public async Task<IActionResult> Index(int companyId)
    {
        await access.Require(companyId,null,"Integrations","View");ViewData["CompanyId"]=companyId;
        ViewBag.Configs=await db.IntegrationConfigs.Where(x=>x.CompanyId==companyId).ToListAsync();ViewBag.Mappings=await db.Mappings.Where(x=>x.CompanyId==companyId).ToListAsync();
        ViewBag.Branches=await db.Branches.Where(x=>x.CompanyId==companyId).ToListAsync();ViewBag.Accounts=await db.Accounts.Where(x=>x.CompanyId==companyId).OrderBy(x=>x.Code).ToListAsync();ViewBag.Catalog=await db.Catalog.Where(x=>x.CompanyId==companyId).ToListAsync();
        return View(await db.SyncLogs.AsNoTracking().Where(x=>x.CompanyId==companyId).OrderByDescending(x=>x.Id).Take(100).ToListAsync());
    }
    [HttpPost] public async Task<IActionResult> Config(int companyId,string provider,string? endpoint,string? secretKeyName)
    {
        await access.Require(companyId,null,"Integrations","Edit");if(!IntegrationService.Providers.Contains(provider))throw new InvalidOperationException("Nguồn không hợp lệ.");
        if(!string.IsNullOrWhiteSpace(endpoint)&&(!Uri.TryCreate(endpoint,UriKind.Absolute,out var uri)||uri.Scheme!="https"))throw new InvalidOperationException("Endpoint phải dùng HTTPS.");
        var c=await db.IntegrationConfigs.SingleOrDefaultAsync(x=>x.CompanyId==companyId&&x.Provider==provider);if(c==null){c=new(){CompanyId=companyId,Provider=provider};db.IntegrationConfigs.Add(c);}c.Endpoint=endpoint??"";c.SecretKeyName=secretKeyName??"";c.Enabled=false;
        access.Audit("Configure","Integration",provider,companyId);await db.SaveChangesAsync();return RedirectToAction(nameof(Index),new{companyId});
    }
    [HttpPost] public async Task<IActionResult> Mapping(int companyId,string provider,string kind,string sourceCode,int localId)
    {
        await access.Require(companyId,null,"Integrations","Edit");if(!IntegrationService.Providers.Contains(provider)||string.IsNullOrWhiteSpace(sourceCode))throw new InvalidOperationException("Ánh xạ không hợp lệ.");
        var valid=kind switch{"Branch"=>await db.Branches.AnyAsync(x=>x.CompanyId==companyId&&x.Id==localId),"Account"=>await db.Accounts.AnyAsync(x=>x.CompanyId==companyId&&x.Id==localId),"CostItem"=>await db.Catalog.AnyAsync(x=>x.CompanyId==companyId&&x.Id==localId&&x.Kind=="CostItem"),"Party"=>await db.Catalog.AnyAsync(x=>x.CompanyId==companyId&&x.Id==localId&&(x.Kind=="Customer"||x.Kind=="Supplier"||x.Kind=="Employee")),_=>false};
        if(!valid)throw new InvalidOperationException("Đích ánh xạ không thuộc công ty hoặc sai loại.");
        var m=await db.Mappings.SingleOrDefaultAsync(x=>x.CompanyId==companyId&&x.Provider==provider&&x.Kind==kind&&x.SourceCode==sourceCode);if(m==null){m=new(){CompanyId=companyId,Provider=provider,Kind=kind,SourceCode=sourceCode};db.Mappings.Add(m);}m.LocalId=localId;
        access.Audit("Mapping","Integration",sourceCode,companyId,null,provider+" / "+kind);await db.SaveChangesAsync();return RedirectToAction(nameof(Index),new{companyId});
    }
    public IActionResult Sample()=>Json(new SourceDocument("PAYROLL-SAMPLE-001","VP","NV01",DateOnly.FromDateTime(DateTime.Today),"DỮ LIỆU MẪU: lương đã duyệt",[new("642","334",15000000,"Chi phí lương mẫu","VP")]));
    [HttpPost] public async Task<IActionResult> ReceiveSample(int companyId,string provider,string payload)
    {
        await access.Require(companyId,null,"Integrations","Create");SourceDocument? source=null;
        try{source=JsonSerializer.Deserialize<SourceDocument>(payload,new JsonSerializerOptions{PropertyNameCaseInsensitive=true});if(source==null)throw new InvalidOperationException("JSON không hợp lệ.");var id=await integration.Receive(companyId,provider,source);return RedirectToAction("Edit","Documents",new{id});}
        catch(Exception e) when(e is InvalidOperationException or JsonException or DbUpdateException)
        {db.ChangeTracker.Clear();db.SyncLogs.Add(new(){CompanyId=companyId,Provider=provider,SourceReference=source?.Reference??"invalid-json",Success=false,Message=e is DbUpdateException?"Mã nguồn trùng hoặc dữ liệu liên kết không hợp lệ.":e.Message});await db.SaveChangesAsync();TempData["Error"]="Tiếp nhận thất bại. Xem nhật ký, sửa ánh xạ / dữ liệu rồi gửi lại cùng mã nguồn.";return RedirectToAction(nameof(Index),new{companyId});}
    }
    // Session-authenticated API. CSRF token is mandatory, just as for interactive forms.
    [HttpPost("api/integrations/{provider}/drafts")]
    public async Task<IActionResult> Receive(string provider,[FromQuery]int companyId,[FromBody]SourceDocument? source)
    {
        if(!ModelState.IsValid||source==null)return BadRequest("JSON chứng từ không hợp lệ.");
        return Ok(new{documentId=await integration.Receive(companyId,provider,source),status="Draft"});
    }
}
