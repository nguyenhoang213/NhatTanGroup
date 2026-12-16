using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.AuthorizationV2;
using NhatTanHRM.Services.AuthorizationV2;

namespace NhatTanHRM.Tests.AuthorizationV2;

internal static class Suite
{
    public static async Task RunAsync(string[] args)
    {


if (args.Contains("--serve-feature-ui")) { await FeatureUiPreview.RunAsync(); return; }
if (args.Contains("--work-deadline-checks")) { await WorkDeadlineInlineChecks.Run((name,pass)=>{if(!pass)throw new Exception(name);Console.WriteLine("PASS: "+name);});return; }
if (args.Contains("--system-assignment-checks")) { await SystemWorkAuthorizationChecks.Run((name,pass)=>{if(!pass)throw new Exception(name);Console.WriteLine("PASS: "+name);});return; }
if (args.Contains("--work-completion-checks")) { await WorkCompletionValidationChecks.Run((name,pass)=>{if(!pass)throw new Exception(name);Console.WriteLine("PASS: "+name);});return; }
if (args.Contains("--profile-files-checks")) { await ProfileChangeFilesChecks.RunAsync((name,pass)=>{if(!pass)throw new Exception(name);Console.WriteLine("PASS: "+name);});return; }
if (args.Contains("--runtime-upload-checks")) { await RuntimeUploadChecks.RunAsync((name,pass)=>{if(!pass)throw new Exception(name);Console.WriteLine("PASS: "+name);});return; }
if (args.Length==2 && args[0]=="--linux-upload-checks") { await LinuxUploadChecks.RunAsync(args[1]); return; }
if (args.Contains("--email-probe")) { await EmailProbeChecks.RunAsync(args); return; }
if (args.Contains("--system-http-checks")) { await SystemHttpChecks.RunAsync(); return; }
if (args.Contains("--system-sql-read-checks")) { await SystemHttpChecks.RunAsync(true); return; }
if (args.Contains("--serve-system-sql-read-ui")) { await SystemHttpChecks.RunAsync(true, true); return; }
if (args.Contains("--shift-copy-checks")) { await ShiftCopyChecks.RunAsync((name, pass) => { if (!pass) throw new Exception(name); Console.WriteLine("PASS: " + name); }); return; }
if (args.Contains("--profile-display-checks")) { EmployeeChangeDisplayChecks.Run((name, pass) => { if (!pass) throw new Exception(name); Console.WriteLine("PASS: " + name); }); return; }
if (args.Contains("--schedule-modal-http-checks")) { await SystemHttpChecks.RunAsync(scheduleOnly: true); return; }
if (args.Contains("--serve-schedule-modal-ui")) { await SystemHttpChecks.RunAsync(serveScheduleUi: true); return; }

// No application startup, connection, EnsureCreated, migration application or database fixture.
var checks = 0;
void Check(string name, bool condition)
{
    if (!condition) throw new Exception($"FAIL: {name}");
    checks++;
    Console.WriteLine($"PASS: {name}");
}
PersonalScheduleTaskChecks.Run(Check);
await CompanyDocumentChecks.RunAsync(Check);
await ProbationChecks.RunAsync(Check);
await ScheduleReviewChecks.RunAsync(Check);
await ShiftCopyChecks.RunAsync(Check);
await ScheduleCopyScopeChecks.RunAsync(Check);
await BrowserPushCompatibilityChecks.RunAsync(Check);
EmployeeChangeDisplayChecks.Run(Check);
WorkTaskCopyEditorChecks.Run(Check);
BrowserPushContentChecks.Run(Check);
await AttendancePunchEditorChecks.RunAsync(Check);
await AttendanceDeviceActivityChecks.RunAsync(Check);
await ProfileChangeFilesChecks.RunAsync(Check);
await RuntimeUploadChecks.RunAsync(Check);
WorkTaskAutoStartChecks.Run(Check);
WorkTaskEditValidationChecks.Run(Check);
WorkDeadlineWorkflowChecks.Run(Check);
await WorkDeadlineInlineChecks.Run(Check);
await WorkCompletionValidationChecks.Run(Check);
DashboardPendingChecks.Run(Check);
WorkTaskDateRangeChecks.Run(Check);
WorkAnalyticsChecks.Run(Check);
await PasswordIdentityChecks.RunAsync(Check);
await EmployeeAccountEmailChecks.RunAsync(Check);
await PublicRecruitmentChecks.RunAsync(Check);
await PasswordRecoveryChecks.RunAsync(Check);
await ExecutiveDashboardChecks.RunAsync(Check);
await PageWorkflowChecks.RunAsync(Check);
await WorkflowAuthorizationSyncChecks.RunAsync(Check);
await EmployeeSeparationChecks.RunAsync(Check);
await AttendanceBranchFilterChecks.RunAsync(Check);
var now = new DateTimeOffset(2026, 12, 3, 0, 0, 0, TimeSpan.Zero);
var account = new AccountStateV2("user", true, null, 1, true, false, 42, true, 7, 3);
var scope = new ScopeSnapshotV2(DataScopeV2.All, 42, 7, 3, new HashSet<int>());
var permissions = PermissionCatalogV2.All.ToDictionary(p => p.Code,
    p => new PermissionStateV2(p.Code, p.Category, true, true, p.Dependencies), StringComparer.Ordinal);
AuthorizationStateV2 State(AccountStateV2? actor = null, ScopeSnapshotV2? dataScope = null,
    string[]? role = null, string[]? defaults = null, Dictionary<string, OverrideEffectV2>? overrides = null) =>
    new(actor ?? account, dataScope ?? scope, permissions, (role ?? []).ToHashSet(StringComparer.Ordinal),
        (defaults ?? []).ToHashSet(StringComparer.Ordinal), overrides ?? new(), 17);
var store = new MemoryStore { State = State() };
var engine = new AuthorizationEngineV2(store, new FixedClock(now));
async Task<AuthorizationDecisionV2> Decide(AuthorizationStateV2 state, string code = "Employees.View")
{ store.State = state; return await engine.CheckAsync("user", code); }

Check("No grant defaults to deny", !(await Decide(State())).Allowed);
foreach (var code in new[] { "Accounts.ResetPassword", "Accounts.ChangeOwnPassword" })
{
    Check(code + " denied without grant", !(await Decide(State(), code)).Allowed);
    Check(code + " SuperAdmin available without grant", (await Decide(State(account with { VerifiedSuperAdmin = true }), code)).Allowed);
    Check(code + " explicit role grant", (await Decide(State(role: [code, "Accounts.View"]), code)).Allowed);
    Check(code + " explicit deny wins", !(await Decide(State(role: [code, "Accounts.View"], overrides: new() { [code] = OverrideEffectV2.Deny }), code)).Allowed);
}
Check("Reset password requires account list permission", !(await Decide(State(role: ["Accounts.ResetPassword"]), "Accounts.ResetPassword")).Allowed);
Check("Own password does not require account management", (await Decide(State(role: ["Accounts.ChangeOwnPassword"]), "Accounts.ChangeOwnPassword")).Allowed);
foreach (var controller in new[] { "CandidateApplicants", "EmployeeContract" })
{
    var entry = NhatTanHRM.Services.AuthorizationV2.Endpoints.EndpointRegistryV2.Find(controller, "Create", "POST")!;
    Check(controller + " create form uses display policy", NhatTanHRM.TagHelpers.AuthorizationV2TagHelper.FormDisplayEntry(entry, true).Verb == "GET");
    Check(controller + " submission retains POST policy", NhatTanHRM.TagHelpers.AuthorizationV2TagHelper.FormDisplayEntry(entry, false).Verb == "POST");
}
Check("Unknown permission including SA is denied", !(await Decide(State(account with { VerifiedSuperAdmin = true }), "Unregistered.View")).Allowed);
Check("Case-mismatched permission is denied", !(await Decide(State(role: ["Employees.View"]), "employees.view")).Allowed);
var decision = await Decide(State(role: ["Employees.View"]));
Check("Role grant and source", decision.Allowed && decision.Source == PermissionSourceV2.Role && decision.PolicyVersion == 17);
decision = await Decide(State(defaults: ["Employees.View"]));
Check("Default grant applies independent of role name", decision.Allowed && decision.Source == PermissionSourceV2.Default);
Check("Inactive role does not veto default", (await Decide(State(account with { RoleActive = false }, defaults: ["Employees.View"]))).Allowed);
Check("Inactive role alone cannot grant", !(await Decide(State(account with { RoleActive = false }, role: ["Employees.View"]))).Allowed);
decision = await Decide(State(overrides: new() { ["Employees.View"] = OverrideEffectV2.Allow }));
Check("User Allow without role/default", decision.Allowed && decision.Source == PermissionSourceV2.UserAllow);
decision = await Decide(State(role: ["Employees.View"], defaults: ["Employees.View"],
    overrides: new() { ["Employees.View"] = OverrideEffectV2.Deny }));
Check("User Deny beats both Role and Default", !decision.Allowed && decision.Source == PermissionSourceV2.UserDeny);
Check("SA beats user Deny", (await Decide(State(account with { VerifiedSuperAdmin = true },
    overrides: new() { ["Employees.View"] = OverrideEffectV2.Deny }))).Source == PermissionSourceV2.SuperAdmin);
foreach (var super in new[] { false, true })
{
    Check($"Inactive account blocked before SA={super}", !(await Decide(State(account with { Active = false, VerifiedSuperAdmin = super }, role: ["Employees.View"]))).Allowed);
    Check($"Locked account blocked before SA={super}", !(await Decide(State(account with { LockoutEnd = now.AddMinutes(1), VerifiedSuperAdmin = super }, role: ["Employees.View"]))).Allowed);
}
Check("Expired lockout permits role grant", (await Decide(State(account with { LockoutEnd = now }, role: ["Employees.View"]))).Allowed);
foreach (var count in new[] { 0, 2 })
    Check($"Role count {count} fails closed", !(await Decide(State(account with { RoleCount = count }, defaults: ["Employees.View"]))).Allowed);
Check("Missing user denied", !(await new AuthorizationEngineV2(new MemoryStore()).CheckAsync("user", "Employees.View")).Allowed);
Check("Missing scope fails closed", !(await Decide(State(role: ["Employees.View"]) with { Scope = null })).Allowed);
Check("SA without configured scope still has All", (await Decide(State(account with { VerifiedSuperAdmin = true }) with { Scope = null })).Scope?.Kind == DataScopeV2.All);
Check("No Employee does not receive default", !(await Decide(State(account with { EmployeeId = null, EmployeeActive = false }, defaults: ["Employees.View"]))).Allowed);
Check("Inactive Employee does not receive default", !(await Decide(State(account with { EmployeeActive = false }, defaults: ["Employees.View"]))).Allowed);
Check("DefaultEligible=false suppresses default", !(await Decide(State(defaults: ["Employees.View"]) with
{ Permissions = permissions.ToDictionary(p => p.Key, p => p.Key == "Employees.View" ? p.Value with { DefaultEligible = false } : p.Value) })).Allowed);
Check("Inactive permission denied even to SA", !(await Decide(State(account with { VerifiedSuperAdmin = true }) with
{ Permissions = permissions.ToDictionary(p => p.Key, p => p.Key == "Employees.View" ? p.Value with { IsActive = false } : p.Value) })).Allowed);

Check("Personal default is configurable", (await Decide(State(defaults: ["PersonalLeave.View"]), "PersonalLeave.View")).Allowed);
Check("Personal has no intrinsic bypass", !(await Decide(State(), "PersonalLeave.View")).Allowed);
Check("Personal UserDeny blocks default", !(await Decide(State(defaults: ["PersonalLeave.View"],
    overrides: new() { ["PersonalLeave.View"] = OverrideEffectV2.Deny }), "PersonalLeave.View")).Allowed);
Check("Personal code does not inherit management code", !(await Decide(State(role: ["Leave.View"]), "PersonalLeave.View")).Allowed);
Check("Personal permission requires active Employee", !(await Decide(State(account with { EmployeeActive = false },
    role: ["PersonalLeave.View"]), "PersonalLeave.View")).Allowed);
store.State = State(role: ["PersonalLeave.View"]);
Check("All account scope still restricts personal owner", (await engine.AuthorizeAsync("user", "PersonalLeave.View", new(42, 8, 99))).Allowed &&
    !(await engine.AuthorizeAsync("user", "PersonalLeave.View", new(43, 7, 3))).Allowed);
Check("Download without View denied", !(await Decide(State(role: ["Contracts.Download"]), "Contracts.Download")).Allowed);
Check("Download with View allowed", (await Decide(State(role: ["Contracts.View", "Contracts.Download"]), "Contracts.Download")).Allowed);
Check("View Deny blocks file despite Download Allow", !(await Decide(State(role: ["Contracts.Download"],
    overrides: new() { ["Contracts.View"] = OverrideEffectV2.Deny }), "Contracts.Download")).Allowed);
Check("Personal View cannot satisfy management download", !(await Decide(State(role: ["PersonalContracts.View", "Contracts.Download"]), "Contracts.Download")).Allowed);
Check("Export report needs View Report Export", !(await Decide(State(role: ["Overtime.View", "Overtime.Export"]), "Overtime.Export")).Allowed &&
    (await Decide(State(role: ["Overtime.View", "Overtime.Report", "Overtime.Export"]), "Overtime.Export")).Allowed);
Check("Device Create does not grant Edit/Delete", !(await Decide(State(role: ["AttendanceDevices.Create"]), "AttendanceDevices.Edit")).Allowed &&
    !(await Decide(State(role: ["AttendanceDevices.Create"]), "AttendanceDevices.Delete")).Allowed);
var cyclic = permissions.ToDictionary(p => p.Key, p => p.Value);
cyclic["Employees.View"] = cyclic["Employees.View"] with { Dependencies = ["Employees.Export"] };
Check("Dependency cycle denied including SA", !(await Decide(State(account with { VerifiedSuperAdmin = true }) with { Permissions = cyclic })).Allowed);
var crossCategory = permissions.ToDictionary(p => p.Key, p => p.Value);
crossCategory["Employees.View"] = crossCategory["Employees.View"] with { Dependencies = ["PersonalLeave.View"] };
Check("Cross-category dependency denied", !(await Decide(State(account with { VerifiedSuperAdmin = true }) with { Permissions = crossCategory })).Allowed);
store.State = State(defaults: ["Employees.View"]);
Check("Default granted before revoke", (await engine.CheckAsync("user", "Employees.View")).Allowed);
store.State = State();
Check("Default revoke effective next call without stale cache", !(await engine.CheckAsync("user", "Employees.View")).Allowed);
store.State = State(role: ["Employees.View"]);
Check("Role still grants after Default revoke", (await engine.CheckAsync("user", "Employees.View")).Allowed);
Check("Business Allow does not grant system administration", !await engine.IsSuperAdminAsync("user"));
store.State = State(account with { VerifiedSuperAdmin = true });
Check("Verified unique SA can administer independent of business grants", await engine.IsSuperAdminAsync("user"));
store.State = State(account with { VerifiedSuperAdmin = true, LockoutEnd = now.AddMinutes(1) });
Check("SA system administration still blocked by lockout", !await engine.IsSuperAdminAsync("user"));
decision = await Decide(State(role: ["Employees.View"], defaults: ["Employees.View"], overrides: new()
    { ["Employees.View"] = OverrideEffectV2.Allow }));
Check("Explicit Allow source wins over both grant sources", decision.Allowed && decision.Source == PermissionSourceV2.UserAllow);
Check("Unknown override effect fails closed", !(await Decide(State(role: ["Employees.View"], overrides: new()
    { ["Employees.View"] = (OverrideEffectV2)99 }))).Allowed);
Check("Personal decision identifies its path", (await Decide(State(role: ["PersonalLeave.View"]), "PersonalLeave.View")).AccessPath == PermissionCategoryV2.Personal);
var removedDependency = permissions.ToDictionary(p => p.Key, p => p.Value);
removedDependency["Contracts.Download"] = removedDependency["Contracts.Download"] with { Dependencies = [] };
Check("Deleting DB dependency cannot weaken manifest dependency", !(await Decide(State(role: ["Contracts.Download"]) with
    { Permissions = removedDependency }, "Contracts.Download")).Allowed);

var resources = new[] { new AuthorizationResourceV2(42, 7, 3), new(43, 7, 3), new(44, 8, 3),
    new(45, 7, 4), new(46, null, 3), new(47, 7, null), new(null, null, null) };
store.State = State();
Check("Denied permission produces empty query", !(await engine.FilterAsync(resources.AsQueryable(), "user", "Employees.View",
    r => r.EmployeeId, r => r.BranchId, r => r.DepartmentId)).Any());
var expectedIds = new Dictionary<DataScopeV2, int[]>
{
    [DataScopeV2.All] = [0, 1, 2, 3, 4, 5, 6], [DataScopeV2.OwnBranch] = [0, 1, 3, 5],
    [DataScopeV2.OwnDepartment] = [0, 1], [DataScopeV2.Self] = [0], [DataScopeV2.CustomBranches] = [2]
};
foreach (var pair in expectedIds)
{
    var selected = pair.Key == DataScopeV2.CustomBranches ? new HashSet<int> { 8 } : new HashSet<int>();
    var currentScope = new ScopeSnapshotV2(pair.Key, 42, 7, 3, selected);
    store.State = State(dataScope: currentScope, role: ["Employees.View"]);
    var filtered = await engine.FilterAsync(resources.AsQueryable(), "user", "Employees.View", r => r.EmployeeId, r => r.BranchId, r => r.DepartmentId);
    Check($"{pair.Key}: IQueryable matches expected resources", filtered.SequenceEqual(pair.Value.Select(i => resources[i])));
    for (var i = 0; i < resources.Length; i++)
        Check($"{pair.Key}: resource {i} matches scope oracle", (await engine.AuthorizeAsync("user", "Employees.View", resources[i])).Allowed == pair.Value.Contains(i));
}
foreach (var invalid in new[]
{
    scope with { Kind = (DataScopeV2)99 }, scope with { Kind = DataScopeV2.CustomBranches },
    scope with { Kind = DataScopeV2.OwnBranch, BranchId = null },
    scope with { Kind = DataScopeV2.OwnDepartment, BranchId = null },
    scope with { Kind = DataScopeV2.OwnDepartment, DepartmentId = null },
    scope with { Kind = DataScopeV2.Self, EmployeeId = null },
    scope with { Kind = DataScopeV2.CustomBranches, CustomBranches = new HashSet<int> { -1 } },
    scope with { CustomBranches = new HashSet<int> { 7 } }
})
{
    Check($"Invalid scope {invalid.Kind}/{invalid.BranchId}/{invalid.DepartmentId} is deny-all", !invalid.IsValid && !invalid.Allows(resources[0]));
    Check("Invalid account scope denies permission", !(await Decide(State(dataScope: invalid, role: ["Employees.View"]))).Allowed);
}

var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(
    "Server=invalid.invalid;Database=NeverConnected;Integrated Security=True;Encrypt=True").Options;
using var db = new ApplicationDbContext(options, new HttpContextAccessor());
foreach (var pair in expectedIds)
{
    var predicate = new ScopeSnapshotV2(pair.Key, 42, 7, 3,
        pair.Key == DataScopeV2.CustomBranches ? new HashSet<int> { 7, 8 } : new HashSet<int>()).Predicate<Employee>(
            e => e.EmployeeID, e => e.BranchID, e => e.DepartmentID);
    var sql = db.Employees.Where(predicate).ToQueryString();
    Check($"SQL Server translates {pair.Key} without client evaluation", sql.Contains("SELECT") && !predicate.ToString().Contains("Invoke"));
    if (pair.Key == DataScopeV2.OwnDepartment)
        Check("OwnDepartment SQL contains both BranchID and DepartmentID AND", sql.Contains("[BranchID]") && sql.Contains("[DepartmentID]") && sql.Contains(" AND "));
}
var newEntities = db.Model.GetEntityTypes().Where(t => t.ClrType.Namespace == typeof(PermissionV2).Namespace).ToArray();
Check("Runtime model matches snapshot", !db.Database.HasPendingModelChanges());
var designModel = db.GetService<IDesignTimeModel>().Model;
Check("Catalog only seeds permission metadata", !designModel.FindEntityType(typeof(DefaultPermissionV2))!.GetSeedData().Any() &&
    !designModel.FindEntityType(typeof(RoleGrantV2))!.GetSeedData().Any() &&
    !designModel.FindEntityType(typeof(SuperAdminV2))!.GetSeedData().Any());
Check("All V2 tables mapped independently", newEntities.Length == 12 && newEntities.All(t => t.BaseType is null));
Check("No cascading V2 foreign keys", newEntities.SelectMany(t => t.GetForeignKeys()).All(f => f.DeleteBehavior == DeleteBehavior.Restrict));
Check("Defaults unique by permission", db.Model.FindEntityType(typeof(DefaultPermissionV2))!.FindPrimaryKey()!.Properties.Single().Name == "PermissionId");
Check("User override unique user/permission", db.Model.FindEntityType(typeof(UserOverrideV2))!.FindPrimaryKey()!.Properties.Count == 2);
Check("Normalized permission unique", db.Model.FindEntityType(typeof(PermissionV2))!.GetIndexes().Any(i => i.IsUnique && i.Properties.Single().Name == "CodeNormalized"));
Check("Long Identity composite keys are nonclustered", new[] { typeof(RoleGrantV2), typeof(UserOverrideV2), typeof(UserScopeBranchV2) }
    .All(type => designModel.FindEntityType(type)!.FindPrimaryKey()!.IsClustered() == false));
Check("Normalized-code check explicitly resolves SQL collation", designModel.FindEntityType(typeof(PermissionV2))!.GetCheckConstraints()
    .Single(c => c.Name == "CK_AuthV2Permissions_Code").Sql.Contains("UPPER([Code]) COLLATE Latin1_General_100_BIN2"));
Check("V2 change tables have SQL rowversion", newEntities.Where(t => typeof(AuthorizationChangeV2).IsAssignableFrom(t.ClrType))
    .All(t => t.FindProperty("RowVersion") is { IsConcurrencyToken: true, ValueGenerated: ValueGenerated.OnAddOrUpdate }));
Check("Cleanup model preserves one Identity role per account", db.Model.FindEntityType(typeof(Microsoft.AspNetCore.Identity.IdentityUserRole<string>))!
    .GetIndexes().Any(i => i.IsUnique && i.Properties.Count == 1 && i.Properties[0].Name == "UserId"));
var migrationIds = db.Database.GetMigrations().ToArray();
var passwordMigrationId = migrationIds.Single(id => id.EndsWith("_AddAccountPasswordPermissions", StringComparison.Ordinal));
var passwordMigration = db.GetService<IMigrationsAssembly>().CreateMigration(db.GetService<IMigrationsAssembly>().Migrations[passwordMigrationId], db.Database.ProviderName!);
Check("Password permission migration only inserts catalog and dependencies", passwordMigration.UpOperations.All(operation =>
    operation is Microsoft.EntityFrameworkCore.Migrations.Operations.InsertDataOperation insert &&
    insert.Table is "AuthV2Permissions" or "AuthV2PermissionDependencies"));
Check("Password permissions are not default eligible", designModel.FindEntityType(typeof(PermissionV2))!.GetSeedData()
    .Where(row => row["Code"] is "Accounts.ResetPassword" or "Accounts.ChangeOwnPassword")
    .Count(row => row["DefaultEligible"] is false) == 2);
Check("MVC endpoint registry includes reset GET and POST", new[] { "GET", "POST" }.All(verb =>
    NhatTanHRM.Services.AuthorizationV2.Endpoints.EndpointRegistryV2.Find("AccountManagement", "ResetPassword", verb) is not null));
var latest = migrationIds.Single(id => id.EndsWith("_AddAuthorizationV2", StringComparison.Ordinal));
Check("Dedicated V2 migration exists", latest.EndsWith("_AddAuthorizationV2"));
var migration = db.GetService<IMigrationsAssembly>().CreateMigration(db.GetService<IMigrationsAssembly>().Migrations[latest], db.Database.ProviderName!);
Check("Migration creates only parallel V2 tables", migration.UpOperations.OfType<Microsoft.EntityFrameworkCore.Migrations.Operations.CreateTableOperation>()
    .All(o => o.Name.StartsWith("AuthV2", StringComparison.Ordinal) || o.Name == "DefaultPermissions"));
Check("Migration does not alter/drop legacy tables", migration.UpOperations.All(o => o is
    Microsoft.EntityFrameworkCore.Migrations.Operations.CreateTableOperation or
    Microsoft.EntityFrameworkCore.Migrations.Operations.CreateIndexOperation or
    Microsoft.EntityFrameworkCore.Migrations.Operations.InsertDataOperation));
bool V2Table(string name) => name.StartsWith("AuthV2", StringComparison.Ordinal) || name == "DefaultPermissions";
Check("All migration index/seed targets are V2 only", migration.UpOperations.All(o => o switch
{
    Microsoft.EntityFrameworkCore.Migrations.Operations.CreateIndexOperation index => V2Table(index.Table),
    Microsoft.EntityFrameworkCore.Migrations.Operations.InsertDataOperation seed => V2Table(seed.Table),
    _ => true
}));
Check("Down only removes newly introduced V2 tables", migration.DownOperations.All(o =>
    o is Microsoft.EntityFrameworkCore.Migrations.Operations.DropTableOperation drop && V2Table(drop.Name)));
var script = db.GetService<IMigrator>().GenerateScript(migrationIds[Array.IndexOf(migrationIds, latest) - 1], latest);
Check("Migration SQL generates offline with V2 checks and seeds", script.Contains("CREATE TABLE [DefaultPermissions]") &&
    script.Contains("CK_AuthV2Overrides_Effect") && script.Contains("PersonalLeave.View"));
var registrations = new ServiceCollection().AddAuthorizationV2().AddAuthorizationV2();
Check("Opt-in DI registration is scoped and idempotent", registrations.Count(d => d.ServiceType == typeof(IAuthorizationStoreV2)) == 1 &&
    registrations.Single(d => d.ServiceType == typeof(AuthorizationEngineV2)).Lifetime == ServiceLifetime.Scoped);
Check("V2 registration does not replace legacy service", registrations.All(d => d.ServiceType != typeof(NhatTanHRM.Services.PermissionService)));
await TagHelperCancellationChecks.RunAsync(db, Check);
await LookupSelectChecks.RunAsync(db, Check);
Console.WriteLine($"PASS: {checks} authorization V2 checks; no database connection opened.");


    }
}

sealed class MemoryStore : IAuthorizationStoreV2
{
    public AuthorizationStateV2? State { get; set; }
    public Task<AuthorizationStateV2?> LoadAsync(string userId, CancellationToken ct = default) => Task.FromResult(State);
}
sealed class FixedClock(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now;
}
