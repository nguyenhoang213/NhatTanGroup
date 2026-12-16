using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using NhatTanHRM.Models;
using NhatTanHRM.Models.AuthorizationV2;
using NhatTanHRM.Services;
using NhatTanHRM.Services.AuthorizationV2;
using NhatTanHRM.Services.AuthorizationV2.Endpoints;

namespace NhatTanHRM.ProductionRoleDeployment;

internal static class OfflineChecks
{
    public static async Task RunAsync()
    {
        RolePlan.Validate();
        var permissions = PermissionCatalogV2.All.ToDictionary(p => p.Code,
            p => new PermissionStateV2(p.Code, p.Category, true, true, p.Dependencies));
        var checks = 0;
        async Task Check(bool expected, Task<bool> result, string description)
        { Program.Require(await result == expected, "Offline check failed: " + description); checks++; }
        foreach (var plan in RolePlan.All)
        {
            var state = new AuthorizationStateV2(new("probe", true, null, 1, true, false, 11, true, 21, 31),
                new(plan.Scope, 11, 21, 31, new HashSet<int>()), permissions,
                plan.Permissions.ToHashSet(StringComparer.Ordinal), new HashSet<string>(), new Dictionary<string, OverrideEffectV2>(), 1);
            var engine = new AuthorizationEngineV2(new Program.Snapshot(state));
            foreach (var permission in PermissionCatalogV2.All)
                await Check(plan.Permissions.Contains(permission.Code), Allowed(engine, permission.Code), plan.Name + ": " + permission.Code);
            await Check(false, engine.IsSuperAdminAsync("probe"), "No business role can administer authorization");
            var evaluator = new EndpointAuthorizationEvaluatorV2(engine);
            await Check(false, Endpoint(evaluator, new(true, "ProtectedAdministration", [], [], System: true)), "System endpoint remains denied");
            await Check(false, Endpoint(evaluator, new(false, "NotCurrentWorkflowApprover", plan.Permissions, [])), "Workflow assignment cannot be bypassed by grants");
            await Check(false, Allowed(engine, "Unknown.Permission"), "Unknown permission denied");
            await Check(false, Allowed(new(new Program.Snapshot(state with { Account = state.Account with { RoleCount = 2 } })), plan.Permissions[0]), "Multiple roles denied");
            await Check(false, Allowed(new(new Program.Snapshot(state with { Account = state.Account with { Active = false } })), plan.Permissions[0]), "Inactive account denied");
            await Check(false, Allowed(new(new Program.Snapshot(state with { Scope = null })), plan.Permissions[0]), "Missing scope denied");
            var deniedCode = plan.Permissions[0];
            await Check(false, Allowed(new(new Program.Snapshot(state with { Overrides = new Dictionary<string, OverrideEffectV2> { [deniedCode] = OverrideEffectV2.Deny } })), deniedCode), "Explicit Deny wins");
            foreach (var code in plan.Permissions.Where(c => permissions[c].Category == PermissionCategoryV2.Personal))
                await Check(false, Resource(engine, code, new(12, 21, 31)), "Personal grant remains Self even with All scope");
            if (plan.Scope == DataScopeV2.OwnBranch)
            {
                await Check(true, Resource(engine, "Employees.Edit", new(12, 21, 32)), "Same branch allowed");
                await Check(false, Resource(engine, "Employees.Edit", new(12, 22, 31)), "Other branch denied");
                await Check(false, Endpoint(evaluator, new(true, "ScheduleBranchScope", ["Schedules.View"], [new(null, 22)])
                    { AllowedScopeKinds = [DataScopeV2.All, DataScopeV2.OwnBranch, DataScopeV2.CustomBranches] }), "Schedule cannot cross branches");
            }
            if (plan.Scope == DataScopeV2.OwnDepartment)
            {
                await Check(true, Resource(engine, "Employees.Edit", new(12, 21, 31)), "Same branch and department allowed");
                await Check(false, Resource(engine, "Employees.Edit", new(12, 21, 32)), "Other department denied");
                await Check(false, Resource(engine, "Employees.Edit", new(12, 22, 31)), "Department ID cannot cross branches");
            }
            Console.WriteLine($"{plan.Name}: {plan.Permissions.Length} explicit grants; recommended account scope={plan.Scope}");
        }
        var admin = typeof(AuthorizationEngineV2).Assembly.GetType("NhatTanHRM.Controllers.AuthorizationV2.AuthorizationV2Controller")!;
        Program.Require(admin.GetCustomAttributes<AuthorizeAttribute>().Any(a => a.Roles == "SuperAdmin"), "Administration must remain SuperAdmin-only");
        Program.Require(!RolePlan.All.Single(p => p.Scope == DataScopeV2.OwnDepartment).Permissions.Any(c => c.StartsWith("Schedules.")), "Do not claim unsupported Department schedules");
        var audit = RolePlan.All.Single(p => p.Code == "NTG-INTERNAL-CONTROL");
        Program.Require(audit.Permissions.Where(c => PermissionCatalogV2.Find(c)!.Category == PermissionCategoryV2.Management && c != "Accounts.ChangeOwnPassword")
            .All(c => c.EndsWith(".View") || c.EndsWith(".History")), "Internal Control contains a management write grant");
        Program.Require(audit.Permissions.Contains("PersonalWorkTasks.Edit") && audit.Permissions.Contains("PersonalWorkTasks.SharedCreate"), "Internal Control must retain authorized personal/group task functions");
        var task = new WorkTask { CreatedByEmployeeId = 11, AssignedToEmployeeId = 11 };
        Program.Require(WorkTaskEditingPolicy.CanEdit(task, 11, null), "Creator can edit own task");
        Program.Require(!WorkTaskEditingPolicy.CanEdit(task, 12, null), "Unrelated person cannot edit private task");
        var workspace = new WorkWorkspace { OwnerEmployeeId = 20, Members = new List<WorkWorkspaceMember> {
            new() { EmployeeId = 12, Role = WorkWorkspaceRole.Manager, IsActive = true },
            new() { EmployeeId = 13, Role = WorkWorkspaceRole.Member, IsActive = true } } };
        Program.Require(WorkTaskEditingPolicy.CanEdit(task, 12, workspace), "Manager can edit tasks in own workspace");
        Program.Require(!WorkTaskEditingPolicy.CanEdit(task, 14, workspace), "Manager rights do not extend to other workspaces");
        Program.Require(!WorkTaskEditingPolicy.CanEdit(task, 13, workspace), "Ordinary membership does not bypass edit configuration");
        Program.Require(!audit.Permissions.Intersect(new[] { "AttendanceClosing.View", "WorkManagement.View", "WorkReports.View", "ExecutiveDashboard.View" }).Any(), "Do not grant View permissions that also authorize writes to Internal Control");
        // Confirm the endpoint declarations relied on for specialized grants still exist.
        foreach (var pair in new[] { ("Employee", "Index"), ("MyProfile", "Index"), ("MySchedule", "Index"), ("PersonalAttendance", "Index"),
            ("EmployeeContract", "Mine"), ("MyWork", "Create"), ("WorkRequests", "Create"), ("AttendanceExplanation", "Create"),
            ("EmployeeChangeRequests", "Approve"), ("Payroll", "Manual"), ("SalarySettings", "Detail"),
            ("WorkSchedule", "Plan"), ("Attendance", "Mapping"), ("EmployeeBiometrics", "Sync"), ("ExecutiveDashboard", "Block"), ("MyPayslips", "Index") })
            Program.Require(EndpointRegistryV2.All.Any(e => e.Controller == pair.Item1 && e.Action == pair.Item2), "Missing endpoint for planned grants");
        Console.WriteLine($"PASS: {checks} engine decisions, protected administration and endpoint declarations. No database, host or device accessed.");
    }
    private static async Task<bool> Allowed(AuthorizationEngineV2 engine, string code) => (await engine.CheckAsync("probe", code)).Allowed;
    private static async Task<bool> Resource(AuthorizationEngineV2 engine, string code, AuthorizationResourceV2 resource) => (await engine.AuthorizeAsync("probe", code, resource)).Allowed;
    private static async Task<bool> Endpoint(EndpointAuthorizationEvaluatorV2 evaluator, EndpointResolutionV2 resolution) => (await evaluator.EvaluateAsync("probe", resolution, 1)).Allowed == true;
}
