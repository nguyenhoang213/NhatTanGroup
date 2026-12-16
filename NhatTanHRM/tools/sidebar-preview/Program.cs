// Local UI preview only. No DbContext, Identity, hosted business services or HRM_DB.
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Razor;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using System.Text.Json;
using NhatTanHRM.Services.AuthorizationV2;

var repo = Directory.GetCurrentDirectory();
while (!Directory.Exists(Path.Combine(repo, "src", "NhatTanHRM.Web", "Views")))
    repo = Directory.GetParent(repo)?.FullName ?? throw new Exception("Repository root not found");
var builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = args, ContentRootPath = repo, WebRootPath = Path.Combine(repo, "src/NhatTanHRM.Web/wwwroot") });
builder.WebHost.UseUrls("http://localhost:5088");
builder.Services.AddSingleton<Microsoft.AspNetCore.DataProtection.IDataProtectionProvider>(new Microsoft.AspNetCore.DataProtection.EphemeralDataProtectionProvider());
builder.Services.AddControllersWithViews();
builder.Services.AddSingleton<IUrlHelperFactory, PreviewUrlFactory>();
foreach (var registration in builder.Services.Where(s => s.ServiceType == typeof(IHostedService) &&
    s.ImplementationType?.FullName == "Microsoft.AspNetCore.DataProtection.Internal.DataProtectionHostedService").ToArray())
    builder.Services.Remove(registration);
var app = builder.Build();
app.UseStaticFiles(new StaticFileOptions { FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(Path.Combine(repo, "src/NhatTanHRM.Web/wwwroot")) });
app.UseRouting();
app.MapGet("/{**path}", async (HttpContext http) =>
{
    var path = http.Request.Path.Value!.Trim('/').Split('/');
    var controller = string.IsNullOrEmpty(path[0]) ? "ManagedAttendance" : path[0];
    var action = path.Length > 1 ? path[1] : "Index";
    var employee = http.Request.Query["role"] == "employee";
    var items = SidebarServiceV2.Entries.Where(e => !employee || e.Area == "personal")
        .Select(e => (Definition: e, Item: new SidebarItemV2(e.Key, e.Title, e.Icon, e.Route, "PreviewOnly", [])));
    var model = new SidebarPreviewV2(employee ? "preview-employee" : "preview-manager", 1, SidebarServiceV2.ArrangeSections(items));
    AccountSidebarSnapshot? account = null;
    if (http.Request.Query.ContainsKey("account"))
    {
        if (!string.Equals(http.Request.Query["account"], "hoang2103", StringComparison.OrdinalIgnoreCase)) return Results.NotFound();
        var snapshotPath = Path.Combine(repo, "artifacts/sidebar-work/hoang2103-sidebar.json");
        if (!File.Exists(snapshotPath)) return Results.NotFound("Chưa có dữ liệu quyền của tài khoản.");
        account = JsonSerializer.Deserialize<AccountSidebarSnapshot>(await File.ReadAllTextAsync(snapshotPath));
        if (account?.Sidebar == null || !account.ReadOnly) return Results.NotFound();
        var authorized = account.Sidebar.Sections.SelectMany(s => s.Groups).SelectMany(g => g.Items).ToDictionary(i => i.Key);
        model = account.Sidebar with { Sections = SidebarServiceV2.ArrangeSections(SidebarServiceV2.Entries
            .Where(e => authorized.ContainsKey(e.Key)).Select(e => (e, authorized[e.Key]))) };
    }
    var route = new Microsoft.AspNetCore.Routing.RouteData();
    route.Values["controller"] = controller; route.Values["action"] = action;
    var context = new ActionContext(http, route, new ActionDescriptor());
    var engine = http.RequestServices.GetRequiredService<IRazorViewEngine>();
    var found = engine.GetView(null, "/Views/Preview/Index.cshtml", true);
    if (!found.Success) throw new Exception(string.Join('\n', found.SearchedLocations));
    var values = new ViewDataDictionary(new EmptyModelMetadataProvider(), new ModelStateDictionary()) { Model = model };
    values["AccountLogin"] = account?.Login;
    values["AccountRoles"] = account?.Roles;
    values["AccountScope"] = account?.VerifiedSuperAdmin == true ? "Toàn hệ thống (SuperAdmin)" : account?.Scope;
    values["AccountPermissions"] = account?.AllowedPermissions;
    values["AccountActive"] = account?.Active;
    var temp = new TempDataDictionary(http, http.RequestServices.GetRequiredService<ITempDataProvider>());
    using var writer = new StringWriter();
    await found.View.RenderAsync(new ViewContext(context, found.View, values, temp, writer, new HtmlHelperOptions()));
    return Results.Content(writer.ToString(), "text/html; charset=utf-8");
});
app.Run();

sealed class PreviewUrlFactory : IUrlHelperFactory
{
    public IUrlHelper GetUrlHelper(ActionContext context) => new PreviewUrl(context);
}
sealed class PreviewUrl(ActionContext context) : IUrlHelper
{
    public ActionContext ActionContext => context;
    public string? Action(UrlActionContext action)
    {
        var values = new Microsoft.AspNetCore.Routing.RouteValueDictionary(action.Values);
        if (context.HttpContext.Request.Query.TryGetValue("account", out var account)) values["account"] = account.ToString();
        var url = "/" + (action.Controller ?? context.RouteData.Values["controller"]) + "/" + (action.Action ?? "Index");
        return Microsoft.AspNetCore.WebUtilities.QueryHelpers.AddQueryString(url, values.ToDictionary(v => v.Key, v => (string?)Convert.ToString(v.Value, System.Globalization.CultureInfo.InvariantCulture)));
    }
    public string? Content(string? path) => path?.Replace("~/", "/");
    public bool IsLocalUrl(string? url) => url?.StartsWith('/') == true;
    public string? Link(string? name, object? values) => RouteUrl(new() { Values = values });
    public string? RouteUrl(UrlRouteContext route) => Action(new() { Values = route.Values });
}
sealed record AccountSidebarSnapshot(string Login, string[] Roles, string? Scope, bool VerifiedSuperAdmin, bool Active,
    string[] AllowedPermissions, SidebarPreviewV2 Sidebar, bool ReadOnly);
