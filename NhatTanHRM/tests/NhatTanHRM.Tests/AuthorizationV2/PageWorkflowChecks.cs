using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using NhatTanHRM.Controllers;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.AuthorizationV2;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;
using NhatTanHRM.Services.AuthorizationV2;
using NhatTanHRM.Services.AuthorizationV2.Endpoints;

namespace NhatTanHRM.Tests.AuthorizationV2;

internal static class PageWorkflowChecks
{
    public static async Task RunAsync(Action<string, bool> check)
    {
        var http = new DefaultHttpContext();
        http.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "workflow-actor"),
            new Claim(ClaimTypes.Role, "SuperAdmin")], "RAM"));
        var temp = new TempDataDictionary(http, new MemoryTempData());
        var controller = new MessageController { ControllerContext = new ControllerContext { HttpContext = http }, TempData = temp,
            Url = new TestUrls(http) };
        temp["Success"] = "Đã cập nhật tài khoản.";
        var fallback = new RedirectToActionResult("Index", "AccountManagement", null);
        check("Normal redirect retains its flash message", ReferenceEquals(controller.RecordSaved(1, fallback), fallback) && temp.ContainsKey("Success"));
        http.Request.Headers["X-Record-Modal"] = "1";
        var saved = (JsonResult)controller.RecordSaved(1, fallback);
        check("Modal JSON returns success text once", Equals(saved.Value!.GetType().GetProperty("message")!.GetValue(saved.Value), "Đã cập nhật tài khoản."));
        check("Modal success cannot repeat on the subsequent list/detail request", !temp.ContainsKey("Success"));
        http.Request.Headers.Remove("X-Record-Modal");

        var accessor = new HttpContextAccessor { HttpContext = http };
        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase("page-workflow-" + Guid.NewGuid()).Options, accessor);
        using var all = db.SuspendAuthorizationScopeV2();
        db.Branches.AddRange(new Branch { BranchId = 1, BranchCode = "RAM-B1", BranchName = "Chi nhánh 1" },
            new Branch { BranchId = 2, BranchCode = "RAM-B2", BranchName = "Chi nhánh 2" });
        db.Positions.Add(new Position { PositionId = 1, PositionCode = "RAM-P1", PositionName = "Chức vụ", CanApproveAllDepartments = true });
        await db.SaveChangesAsync();
        var positions = new PositionController(db) { ControllerContext = new ControllerContext { HttpContext = http }, TempData = temp };
        await positions.Edit(1, new Position { PositionId = 1, PositionCode = "RAM-P1", PositionName = "Đổi tên", isActive = true });
        check("Editing a position without the removed checkbox preserves existing approval eligibility",
            (await db.Positions.FindAsync(1)) is { CanApproveAllDepartments: true, PositionName: "Đổi tên" });

        var store = new WorkflowStore();
        var engine = new AuthorizationEngineV2(store);
        var permissions = new PermissionService(db, accessor, null!, engine);
        var branches = new BranchController(db, new ApprovalWorkflowService(db, permissions), permissions, new ConfigurationBuilder().Build());
        var result = (ViewResult)await branches.Workflows(null, null, default);
        var model = (ApprovalWorkflowPage)result.Model!;
        check("Workflow page lists only branches allowed by ApprovalWorkflows.View", model.Branches.Count == 1 && model.Branches[0].Id == 1);
        check("Workflow page chooses an allowed branch by default", model.BranchId == 1);
        check("Workflow page rejects an out-of-scope branch", await branches.Workflows(2, null, default) is ForbidResult);
        check("Workflow page rejects an unknown request type", await branches.Workflows(1, "unknown", default) is BadRequestObjectResult);
        db.Departments.Add(new Department { DepartmentId = 1, DepartmentCode = "RAM-D1", DepartmentName = "Phòng RAM" });
        db.Employees.AddRange(
            new Employee { EmployeeID = 42, EmployeeCode = "RAM42", LastName = "Nhân viên", FirstName = "Riêng", BranchID = 1, DepartmentID = 1, isActive = true },
            new Employee { EmployeeID = 43, EmployeeCode = "RAM43", LastName = "Người duyệt", FirstName = "Nghỉ", BranchID = 1, isActive = true },
            new Employee { EmployeeID = 44, EmployeeCode = "RAM44", LastName = "Người duyệt", FirstName = "Tăng ca", BranchID = 1, isActive = true },
            new Employee { EmployeeID = 45, EmployeeCode = "RAM45", LastName = "Nhân viên", FirstName = "Phòng", BranchID = 1, DepartmentID = 1, isActive = true });
        ApprovalWorkflow Config(string type, int reviewer, int? employee = null, int? department = null) => new()
        {
            BranchId = 1, RequestTypeCode = type, EmployeeId = employee, DepartmentId = department, CreatedBy = "RAM", UpdatedBy = "RAM",
            Steps = [new ApprovalWorkflowStep { StepOrder = 2, Approvers = [new ApprovalWorkflowApprover { EmployeeId = reviewer }] }]
        };
        db.ApprovalWorkflows.AddRange(Config(ApprovalRequestTypes.Leave, 43), Config(ApprovalRequestTypes.Overtime, 44),
            Config(ApprovalRequestTypes.Leave, 44, department: 1), Config(ApprovalRequestTypes.Leave, 43, employee: 42),
            Config(ApprovalRequestTypes.AttendanceClosing, 44), Config(ApprovalRequestTypes.AttendanceClosing, 43, employee: 42));
        await db.SaveChangesAsync();
        var fullPanel = (BranchWorkflowPanel)((PartialViewResult)await branches.WorkflowPanel(1, ApprovalRequestTypes.Leave, default, true)).Model!;
        var ownRows = fullPanel.EmployeeWorkflows[42];
        check("All-types panel includes every registered request type for every employee", fullPanel.AllRequestTypes &&
            fullPanel.EmployeeWorkflows.Count == 4 && fullPanel.EmployeeWorkflows.Values.All(rows => rows.Count == ApprovalRequestTypes.All.Count));
        check("All-types panel retains distinct reviewers for different request types", ownRows.Single(row => row.RequestTypeCode == ApprovalRequestTypes.Leave).Level2.SequenceEqual([43]) &&
            ownRows.Single(row => row.RequestTypeCode == ApprovalRequestTypes.Overtime).Level2.SequenceEqual([44]));
        check("All-types panel applies employee then department then branch inheritance independently", ownRows.Single(row => row.RequestTypeCode == ApprovalRequestTypes.Leave).Source == "override" &&
            fullPanel.EmployeeWorkflows[45].Single(row => row.RequestTypeCode == ApprovalRequestTypes.Leave) is { Source: "department", Level2: var departmentPeople } && departmentPeople.SequenceEqual([44]) &&
            ownRows.Single(row => row.RequestTypeCode == ApprovalRequestTypes.Overtime).Source == "default");
        check("Branch-only request types ignore legacy employee overrides", ownRows.Single(row => row.RequestTypeCode == ApprovalRequestTypes.AttendanceClosing) is
            { BranchOnly: true, Source: "default", Level2: var branchPeople } && branchPeople.SequenceEqual([44]));
        check("All-types panel resolves reviewer names from every request type", fullPanel.ApproverNames.ContainsKey(43) && fullPanel.ApproverNames.ContainsKey(44));
        check("Missing and unauthorized reviewers are identified per request type", !ownRows.Single(row => row.RequestTypeCode == ApprovalRequestTypes.Payroll).Valid && !ownRows.Single(row => row.RequestTypeCode == ApprovalRequestTypes.Overtime).Valid);
        check("All-types panel denies an out-of-scope branch", await branches.WorkflowPanel(2, ApprovalRequestTypes.Leave, default, true) is ForbidResult);
        var endpoint = EndpointRegistryV2.Find("Branch", "Workflows", "GET")!;
        var resolver = new EndpointResourceResolverV2(db);
        var evaluator = new EndpointAuthorizationEvaluatorV2(engine);
        var page = await resolver.ResolveAsync(endpoint, new Dictionary<string, object?>(), store.Actor);
        check("Workflow menu uses the existing workflow permission with scoped access", page.Permissions.SequenceEqual(["ApprovalWorkflows.View"]) &&
            (await evaluator.EvaluateAsync("workflow-actor", page, 1)).Allowed == true);
        var outside = await resolver.ResolveAsync(endpoint, new Dictionary<string, object?> { ["id"] = 2 }, store.Actor);
        check("Workflow endpoint denies a branch outside the granted scope", (await evaluator.EvaluateAsync("workflow-actor", outside, 1)).Allowed == false);
        store.Allow = false;
        check("Workflow page requires the existing View permission", await branches.Workflows(null, null, default) is ForbidResult);
        check("All workflow/page checks use EF InMemory only", db.Database.ProviderName == "Microsoft.EntityFrameworkCore.InMemory");
    }
    private sealed class WorkflowStore : IAuthorizationStoreV2
    {
        public bool Allow { get; set; } = true;
        public AccountStateV2 Actor { get; } = new("workflow-actor", true, null, 1, true, false, 42, true, 1, null);
        public Task<AuthorizationStateV2?> LoadAsync(string userId, CancellationToken ct = default) => Task.FromResult<AuthorizationStateV2?>(new(
            Actor, new ScopeSnapshotV2(DataScopeV2.CustomBranches, 42, 1, null, new HashSet<int> { 1 }),
            PermissionCatalogV2.All.ToDictionary(p => p.Code, p => new PermissionStateV2(p.Code, p.Category, true, true, p.Dependencies)),
            (Allow ? new[] { "ApprovalWorkflows.View" } : []).ToHashSet(), new HashSet<string>(), new Dictionary<string, OverrideEffectV2>(), 1));
    }
    private sealed class MemoryTempData : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }
    private sealed class MessageController : Controller { }
    private sealed class TestUrls(HttpContext http) : IUrlHelper
    {
        public ActionContext ActionContext { get; } = new(http, new RouteData(), new ActionDescriptor());
        public string? Action(UrlActionContext context) => "/AccountManagement/Details/1";
        public string? Content(string? path) => path;
        public bool IsLocalUrl(string? url) => true;
        public string? Link(string? name, object? values) => null;
        public string? RouteUrl(UrlRouteContext context) => null;
    }
}
