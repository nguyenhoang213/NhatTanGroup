using System.Security.Claims;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;
using NhatTanHRM.Services;
using NhatTanHRM.Data;
using Microsoft.EntityFrameworkCore;

namespace NhatTanHRM.TagHelpers;

// Native selects remain the binding and validation source. One adapter covers full pages and fragments.
[HtmlTargetElement("select")]
public sealed class LookupSelectTagHelper(PermissionService permissions, ApplicationDbContext db) : TagHelper
{
    public override int Order => 1100;
    [HtmlAttributeName("lookup-kind")] public string? Kind { get; set; }
    [HtmlAttributeName("lookup-create")] public bool? CanCreate { get; set; }
    [ViewContext, HtmlAttributeNotBound] public ViewContext ViewContext { get; set; } = null!;
    public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
    {
        output.Attributes.RemoveAll("lookup-kind"); output.Attributes.RemoveAll("lookup-create");
        var controller = ViewContext.RouteData.Values["controller"]?.ToString();
        if (controller == "AuthorizationV2" || output.Attributes.ContainsName("data-lookup-ignore")) return;
        var name = output.Attributes["name"]?.Value?.ToString()?.Split('.').Last().ToLowerInvariant();
        var id = output.Attributes["id"]?.Value?.ToString();
        var kind = Kind ?? name switch {
            "branchid" or "branchids" => "branch", "departmentid" or "departmentids" => "department",
            "positionid" or "positionids" => "position", "contracttypeid" => "contract-type",
            "shiftid" => "shift", "templateversionid" => "salary-template",
            "workgroupid" => "work-group", "personalgroupid" => "personal-group", "customstatusid" => "work-status", "labelids" => "work-label", _ => null };
        if (kind is null && id == "template-component") kind = "salary-component";
        if (kind is null) return;
        var definition = kind switch {
            "branch" => ("Branches.Create", "/Branch/Create", true),
            "department" => ("Departments.Create", "/Department/Create", true),
            "position" => ("Positions.Create", "/Position/Create", true),
            "contract-type" => ("ContractTypes.Create", "/ContractType/Create", true),
            "shift" => ("Shifts.Create", "/WorkShift/Edit", true),
            "salary-component" => ("PayrollComponents.Manage", "/PayrollComponents/Edit", true),
            "salary-template" => ("PayrollTemplates.Manage", "/PayrollTemplates/Edit", true),
            "work-group" => ("PersonalWorkspaces.CreateGroup", "/MyWork/Index", false),
            "personal-group" => ("PersonalWorkGroups.Create", "/MyWork/Index", false),
            "work-label" or "work-status" => ("PersonalWorkspaces.Configure", "/Workspaces/Metadata", false),
            _ => ("", "", false) };
        if (definition.Item1.Length == 0) return;
        output.Attributes.SetAttribute("data-lookup-kind", kind);
        output.Attributes.SetAttribute("data-lookup-refresh", ViewContext.HttpContext.Request.Path + ViewContext.HttpContext.Request.QueryString);
        var actor = ViewContext.HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
        var scope = actor is null ? null : await permissions.GetScopeAsync(actor, definition.Item1, ViewContext.HttpContext.RequestAborted);
        if (kind is "work-group" or "work-label" or "work-status")
        {
            if (actor is null || !await permissions.AllowsAsync(actor, "PersonalWorkTasks.View", ct: ViewContext.HttpContext.RequestAborted) ||
                !await permissions.AllowsAsync(actor, "PersonalWorkTasks.SharedView", ct: ViewContext.HttpContext.RequestAborted)) scope = null;
            var model = ViewContext.ViewData.Model;
            var workspaceValue = model?.GetType().GetProperty("WorkspaceId")?.GetValue(model);
            if (workspaceValue is null && ViewContext.ViewData["MetadataCatalog"] is { } catalog)
                workspaceValue = catalog.GetType().GetProperty("WorkspaceId")?.GetValue(catalog);
            if (int.TryParse(workspaceValue?.ToString(), out var workspaceId) && scope?.EmployeeId is int employee)
            {
                output.Attributes.SetAttribute("data-lookup-workspace", workspaceId);
                var workspace = await db.WorkWorkspaces.AsNoTracking().Include(w => w.Members).Include(w => w.Settings)
                    .SingleOrDefaultAsync(w => w.Id == workspaceId, ViewContext.HttpContext.RequestAborted);
                if (workspace is null || workspace.IsArchived || (kind == "work-group"
                        ? !WorkWorkspaceConfigurationPolicy.Allows(workspace, employee, "CreateGroup")
                        : !WorkWorkspaceAccess.CanManage(workspace, employee))) scope = null;
            }
            else scope = null;
        }
        if (kind is "salary-component" or "salary-template")
        {
            var viewScope = actor is null ? null : await permissions.GetScopeAsync(actor, kind == "salary-component" ? "PayrollComponents.View" : "PayrollTemplates.View", ViewContext.HttpContext.RequestAborted);
            if (viewScope?.Company != true) scope = null;
            if (kind == "salary-template")
            {
                var formulaScope = actor is null ? null : await permissions.GetScopeAsync(actor, "PayrollTemplates.Formula", ViewContext.HttpContext.RequestAborted);
                if (formulaScope?.Company != true) scope = null;
            }
        }
        if (CanCreate != false && scope is not null && (!definition.Item3 || scope.Company))
            output.Attributes.SetAttribute("data-lookup-create", definition.Item2);
    }
}
