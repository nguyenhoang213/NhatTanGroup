using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Razor.TagHelpers;
using NhatTanHRM.Data;
using NhatTanHRM.Models.AuthorizationV2;
using NhatTanHRM.Services;
using NhatTanHRM.Services.AuthorizationV2;
using NhatTanHRM.TagHelpers;

namespace NhatTanHRM.Tests.AuthorizationV2;

internal static class LookupSelectChecks
{
    public static async Task RunAsync(ApplicationDbContext db, Action<string, bool> check)
    {
        var definitions = new[] { ("BranchID", "branch"), ("DepartmentID", "department"), ("PositionID", "position"),
            ("Contract.ContractTypeID", "contract-type"), ("shiftId", "shift"), ("templateVersionId", "salary-template"), ("PersonalGroupId", "personal-group") };
        async Task<TagHelperOutput> Render(string name, bool super, string controller = "Employee")
        {
            var http = new DefaultHttpContext();
            http.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "lookup-user")], "test"));
            http.Request.Path = "/Employee/Create";
            var state = new AuthorizationStateV2(new("lookup-user", true, null, 1, true, super, 1, true, 1, 1),
                new(DataScopeV2.All, 1, 1, 1, new HashSet<int>()),
                PermissionCatalogV2.All.ToDictionary(p => p.Code, p => new PermissionStateV2(p.Code,p.Category,true,false,p.Dependencies)),
                new HashSet<string>(), new HashSet<string>(), new Dictionary<string,OverrideEffectV2>(), 1);
            var permissions = new PermissionService(db, new HttpContextAccessor { HttpContext = http }, null!, new AuthorizationEngineV2(new Store(state)));
            var view = new ViewContext { HttpContext = http, RouteData = new(), ViewData = new ViewDataDictionary(new EmptyModelMetadataProvider(),new ModelStateDictionary()) };
            view.RouteData.Values["controller"] = controller;
            var helper = new LookupSelectTagHelper(permissions, db) { ViewContext = view };
            var output = new TagHelperOutput("select", new TagHelperAttributeList { { "name", name } }, (_,_) => Task.FromResult<TagHelperContent>(new DefaultTagHelperContent()));
            await helper.ProcessAsync(new TagHelperContext(new TagHelperAttributeList(), new Dictionary<object,object>(), "lookup"), output);
            return output;
        }
        foreach(var (name,kind) in definitions)
        {
            var denied = await Render(name,false);
            check("Lookup: search remains available without create permission: " + kind, denied.Attributes["data-lookup-kind"]?.Value?.ToString() == kind);
            check("Lookup: no create control without permission: " + kind, !denied.Attributes.ContainsName("data-lookup-create"));
            var allowed = await Render(name,true);
            check("Lookup: authorized create route: " + kind, allowed.Attributes.ContainsName("data-lookup-create"));
            check("Lookup: refresh uses original authorized form: " + kind, allowed.Attributes["data-lookup-refresh"]?.Value?.ToString() == "/Employee/Create");
        }
        var roles = await Render("RoleId",true,"AuthorizationV2");
        check("Lookup never applies to authorization roles", !roles.Attributes.ContainsName("data-lookup-kind"));
        var approval = await Render("ApprovalWorkflowId",true);
        check("Lookup never applies to approval workflows", !approval.Attributes.ContainsName("data-lookup-kind"));
        var status = await Render("Status",true);
        check("Lookup does not reinterpret business status enums as catalogs", !status.Attributes.ContainsName("data-lookup-kind"));
    }
    private sealed class Store(AuthorizationStateV2 state) : IAuthorizationStoreV2
    {
        public Task<AuthorizationStateV2?> LoadAsync(string userId, CancellationToken ct = default) => Task.FromResult<AuthorizationStateV2?>(state);
    }
}
