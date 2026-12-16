// RAM-only rendering fixture. No DbContext, application startup, hosted workers, or production controllers.
using System.Security.Claims;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Razor;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Models.AuthorizationV2;
using NhatTanHRM.Services;
using NhatTanHRM.Services.Payroll;
using NhatTanHRM.Services.AuthorizationV2;

var repo = Directory.GetCurrentDirectory();
var builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = args, EnvironmentName = "Development", ContentRootPath = repo, WebRootPath = Path.Combine(repo, "src/NhatTanHRM.Web/wwwroot") });
builder.WebHost.UseUrls("http://localhost:5077");
builder.Services.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
builder.Services.AddControllersWithViews(); builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<IUrlHelperFactory, PreviewUrls>();
builder.Services.AddScoped(provider => new PermissionService(null!, provider.GetRequiredService<IHttpContextAccessor>(), null!, new AuthorizationEngineV2(new PreviewStore())));
foreach (var registration in builder.Services.Where(s => s.ServiceType == typeof(IHostedService) && s.ImplementationType?.FullName == "Microsoft.AspNetCore.DataProtection.Internal.DataProtectionHostedService").ToArray())
    builder.Services.Remove(registration);
var app = builder.Build(); app.UseStaticFiles(new StaticFileOptions { FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(Path.Combine(repo, "src/NhatTanHRM.Web/wwwroot")) });
app.UseRouting();
var template = new PayrollTemplate { Id = 1, Code = "VAN_PHONG", Name = "Nhân viên văn phòng", LatestVersion = 1, RowVersion = [1] };
var component = new PayrollComponent { Id = 1, Code = "PC_TRACH_NHIEM", Name = "Phụ cấp trách nhiệm", Group = PayrollValueGroup.Income, Source = PayrollValueSource.Personal, Required = true, RowVersion = [1] };
var bonus = new PayrollComponent { Id = 2, Code = "THUONG_KPI", Name = "Thưởng KPI", Group = PayrollValueGroup.Income, Source = PayrollValueSource.Manual, Required = true, RowVersion = [1] };
var templateVersion = new PayrollTemplateVersion { Id = 1, TemplateId = 1, Template = template, Name = template.Name, Number = 1, EffectiveFrom = new(2026, 1, 1),
    Components = [new() { ComponentId = 1, Code = component.Code, DisplayName = component.Name, Source = component.Source, Group = component.Group, Required = true, Unit = "đồng" }] };
template.Versions = [templateVersion];
app.MapGet("/fixture/salary.xlsx", () => Results.File(PayrollSalaryExcel.Write([
    new(2, "NV001", 10_000_000, 26, "VAN_PHONG", 1, new(2027,1,1), null, "Thiết lập minh họa RAM", null, [], [])], []), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"));
var salary = new EmployeeSalaryVersion { Id = 1, EmployeeId = 1, TemplateVersionId = 1, TemplateVersion = templateVersion, MonthlySalary = 10_000_000, RequiredDays = 26, EffectiveFrom = new(2026, 1, 1), Reason = "Thiết lập minh họa RAM", CreatedBy = "preview", CreatedAt = DateTimeOffset.UtcNow, Parameters = [new() { Code = component.Code, Value = 500_000 }] };
var payrollTemplate=new PayrollTemplateVersion{Id=2,TemplateId=1,Template=template,Name=template.Name,Number=2,Components=[
    new(){Code="LUONG_THEO_CONG",DisplayName="Lương theo công",Group=PayrollValueGroup.Income,Source=PayrollValueSource.Formula,Formula="DON_GIA_CONG*CONG_HUONG_LUONG",RoundingDigits=0,Required=true,ShowInTable=true},
    new(){Code="THUONG_KPI",DisplayName="Thưởng KPI",Group=PayrollValueGroup.Income,Source=PayrollValueSource.Manual,RoundingDigits=0,Required=true,ShowInTable=true},
    new(){Code="PC_TRACH_NHIEM",DisplayName="Phụ cấp trách nhiệm",Group=PayrollValueGroup.Income,Source=PayrollValueSource.Personal,Required=true,ShowInTable=true},
    new(){Code="KHAU_TRU",DisplayName="Khấu trừ",Group=PayrollValueGroup.Deduction,Source=PayrollValueSource.Manual,RoundingDigits=0,Required=true,ShowInTable=true}]};
var batch=new PayrollBatch{Id=1,BranchId=1,Month=new(2026,11,1),LatestVersion=1,RowVersion=[1]};
var batchVersion=new PayrollBatchVersion{Id=1,BatchId=1,Batch=batch,Number=1,Status=PayrollBatchStatus.Draft,AttendanceVersionId=1,AttendanceRevision=1};
var amounts=new Dictionary<string,decimal>{{"THUONG_KPI",1_000_000},{"KHAU_TRU",630_000}};
PayrollEmployeeResult FixtureResult()
{
    var calculation=new PayrollCalculationService(new()).Calculate(10_000_000,26,payrollTemplate.Components.Select(PayrollSetupService.ToCalculation).ToArray(),new Dictionary<string,decimal>{{"CONG_HUONG_LUONG",25}},new Dictionary<string,decimal>{{component.Code,500_000}},amounts);
    var options=new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web);
    return new(){Id=1,BatchVersionId=1,BatchVersion=batchVersion,EmployeeId=1,EmployeeCode="NV001",EmployeeName="Nhân viên minh họa",DepartmentName="HCNS",TemplateVersionId=2,TotalIncome=calculation.Income,TotalDeductions=calculation.Deductions,Net=calculation.Net,CalculatedAt=DateTimeOffset.UtcNow,
        TraceJson=System.Text.Json.JsonSerializer.Serialize(calculation,options),SalaryJson=System.Text.Json.JsonSerializer.Serialize(new PayrollEffectiveConfiguration(1,1,2,new(2026,1,1),null,10_000_000,26,new Dictionary<string,decimal>()),options),Values=calculation.Values.Select(p=>new PayrollEmployeeValue{Code=p.Key,Name=p.Key,Value=p.Value}).ToList()};
}
app.MapMethods("/{**path}", ["GET", "POST"], async (HttpContext http) =>
{
    http.Response.Headers.CacheControl = "private, no-store";
    http.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "preview")], "OfflinePreview"));
    var parts = http.Request.Path.Value!.Trim('/').Split('/'); var controller = parts[0]; var action = parts.ElementAtOrDefault(1) ?? "Index";
    http.Request.RouteValues["controller"] = controller; http.Request.RouteValues["action"] = action;
    if (http.Request.Method == "POST")
    {
        if (http.Request.Query.ContainsKey("reject")) return Results.BadRequest(new { message = "Dữ liệu minh họa bị từ chối." });
        if (controller == "SalarySettings" && action == "Save")
        {
            // UI fixture state only: production validation/authorization is exercised by PayrollTests.
            var input = await http.Request.ReadFromJsonAsync<SalaryVersionForm>();
            if (input!.ExpectedVersionId != salary.Id) return Results.Conflict(new { message = "Phiên bản minh họa đã thay đổi." });
            salary.Id++; salary.MonthlySalary = input.MonthlySalary; salary.RequiredDays = input.RequiredDays;
            salary.EffectiveFrom = input.EffectiveFrom; salary.Reason = input.Reason;
            return Results.Json(new { success = true });
        }
        if(controller=="Payroll" && action=="Manual")
        {
            var input=await http.Request.ReadFromJsonAsync<PayrollManualCommand>();amounts[input!.Code]=input.Value;batch.RowVersion=[(byte)(batch.RowVersion[0]+1)];
            return Results.Json(new{success=true});
        }
        if (action == "ImportPreview")
        {
            var upload = (await http.Request.ReadFormAsync()).Files.Single(); using var stream = new MemoryStream(); await upload.CopyToAsync(stream);
            var rows = PayrollSalaryExcel.Read(stream.ToArray());
            return Results.Json(new { valid = rows.All(r => r.Errors.Count == 0), token = "RAM_UI_STUB_ONLY", rows = rows.Select(r => new { r.Row,r.EmployeeCode,r.MonthlySalary,r.RequiredDays,r.TemplateCode,r.TemplateVersion,r.EffectiveFrom,r.Errors }) });
        }
        if (action == "Preview")
        {
            var input = await http.Request.ReadFromJsonAsync<PayrollFormulaPreviewForm>();
            try { return Results.Json(new { result = new PayrollFormulaEngine().Compile(input!.Formula).Evaluate(input.Values) }); }
            catch (PayrollFormulaException e) { return Results.BadRequest(new { message = e.Message }); }
        }
        // Explicit UI stub: this response does not persist a salary or emulate application authorization.
        return Results.Json(new { success = true, id = 1 });
    }
    object model; string view;
    if(controller=="Payroll")
    {
        if(action=="Detail")
        {model=new PayrollResultDetail(FixtureResult(),payrollTemplate,amounts.Select(p=>new PayrollManualInput{BatchVersionId=1,EmployeeId=1,Code=p.Key,Value=p.Value,Note="Minh họa RAM"}).ToArray(),Convert.ToBase64String(batch.RowVersion),true,true);view="/Views/Payroll/_Detail.cshtml";}
        else
        {model=new PayrollBatchPage(batch.Month,[new PayrollBatchBranch(1,"Nhật Tân — Văn phòng",batch,batchVersion,[FixtureResult()],new HashSet<string>{"Calculate","ManualIncome","ManualDeduction","Submit"},null){Columns=payrollTemplate.Components.Select(c=>new PayrollGridColumn(c.Code,c.DisplayName,c.Group,c.Source,new HashSet<long>{2},c.SortOrder){Sources=new Dictionary<long,PayrollValueSource>{{2,c.Source}}}).ToArray()}]);view="/Views/Payroll/Index.cshtml";}
    }
    else if (controller == "PayrollComponents" && action == "Edit")
    {
        var existing = parts.Length > 2 || http.Request.Query.ContainsKey("id");
        model = new PayrollComponentForm { Id = existing ? component.Id : 0, Code = existing ? component.Code : "",
            Name = existing ? component.Name : "", Group = component.Group, Source = component.Source,
            Unit = component.Unit, RowVersion = existing ? Convert.ToBase64String(component.RowVersion) : "" };
        view = "/Views/PayrollComponents/Edit.cshtml";
    }
    else if (controller == "PayrollComponents") { model = new[] { component, bonus }; view = "/Views/PayrollComponents/Index.cshtml"; }
    else if (controller == "PayrollTemplates" && action == "Edit")
    {
        model = new PayrollTemplateEditor(new() { Code = "VAN_PHONG", Name = "Nhân viên văn phòng", EffectiveFrom = new(2026, 12, 1),
            Lines = [new() { ComponentId = 1, DisplayName = component.Name, Source = component.Source, Required = true, ShowOnPayslip = true }] }, [component, bonus]);
        view = "/Views/PayrollTemplates/Edit.cshtml";
    }
    else if (controller == "PayrollTemplates") { model = new[] { template }; view = "/Views/PayrollTemplates/Index.cshtml"; }
    else if (controller == "SalarySettings" && action == "Detail")
    { model = new SalaryEmployeeDetail(1, "NV001", "Nhân viên minh họa", [salary], [templateVersion], true); view = "/Views/SalarySettings/_Detail.cshtml"; }
    else
    {
        model = new SalarySettingsPage(new(2026, 12, 1), null, null, false,
            [new(1, "NV001", "Nhân viên minh họa", 1, "Nhật Tân — Văn phòng", 1, "HCNS", 1, "Chuyên viên", salary),
             new(2, "NV002", "Chưa thiết lập lương", 2, "Nhật Tân — Khách sạn", 2, "Lễ tân", 2, "Nhân viên", null)], [templateVersion], true, true, true, 1, 2);
        view = "/Views/SalarySettings/Index.cshtml";
    }
    var values = new ViewDataDictionary(new EmptyModelMetadataProvider(), new ModelStateDictionary()) { Model = model };
    values["ReadOnly"] = http.Request.Query["readOnly"] == "true";
    var context = new ActionContext(http, new(), new ActionDescriptor()); context.RouteData.Values["controller"] = controller; context.RouteData.Values["action"] = action;
    var found = http.RequestServices.GetRequiredService<IRazorViewEngine>().GetView(null, view, false);
    if (!found.Success) throw new Exception("View not found: " + view);
    using var writer = new StringWriter();
    await found.View.RenderAsync(new ViewContext(context, found.View, values, new TempDataDictionary(http, http.RequestServices.GetRequiredService<ITempDataProvider>()), writer, new()));
    var html = writer.ToString();
    if (action != "Detail") html = "<!doctype html><html lang='vi'><head><meta charset='utf-8'><meta name='viewport' content='width=device-width,initial-scale=1'><link rel='stylesheet' href='/lib/bootstrap/dist/css/bootstrap.min.css'><link rel='stylesheet' href='/css/design-system.css'><link rel='stylesheet' href='/css/module-workspace.css'></head><body class='hrms-ui' style='font-family:Arial;background:#f5f7fb'><main class='content p-3'>" + html + "</main><script src='/js/ui-lifecycle.js'></script><script src='/lib/bootstrap/dist/js/bootstrap.bundle.min.js'></script><script src='/js/"+(controller=="Payroll"?"payroll-batch":"payroll-setup")+".js'></script><script src='/js/salary-inline.js'></script></body></html>";
    return Results.Content(html, "text/html; charset=utf-8");
});
await app.RunAsync();

sealed class PreviewStore : IAuthorizationStoreV2
{
    public Task<AuthorizationStateV2?> LoadAsync(string userId, CancellationToken ct = default) => Task.FromResult<AuthorizationStateV2?>(new(
        new(userId, true, null, 1, true, true, 1, true, 1, 1), new(DataScopeV2.All, 1, 1, 1, new HashSet<int>()),
        PermissionCatalogV2.All.ToDictionary(p => p.Code, p => new PermissionStateV2(p.Code, p.Category, true, false, p.Dependencies)),
        new HashSet<string>(), new HashSet<string>(), new Dictionary<string, OverrideEffectV2>(), 1));
}
sealed class PreviewUrls : IUrlHelperFactory { public IUrlHelper GetUrlHelper(ActionContext context) => new PreviewUrl(context); }
sealed class PreviewUrl(ActionContext context) : IUrlHelper
{
    public ActionContext ActionContext => context;
    public string? Action(UrlActionContext c)
    {
        var values = new Microsoft.AspNetCore.Routing.RouteValueDictionary(c.Values);
        return Microsoft.AspNetCore.WebUtilities.QueryHelpers.AddQueryString("/" + (c.Controller ?? context.RouteData.Values["controller"]?.ToString()) + "/" + (c.Action ?? "Index"), values.ToDictionary(p => p.Key, p => (string?)Convert.ToString(p.Value, System.Globalization.CultureInfo.InvariantCulture)));
    }
    public string? Content(string? path) => path?.Replace("~/", "/");
    public bool IsLocalUrl(string? url) => url?.StartsWith('/') == true;
    public string? Link(string? name, object? values) => RouteUrl(new() { Values = values });
    public string? RouteUrl(UrlRouteContext c) => Action(new() { Values = c.Values });
}
