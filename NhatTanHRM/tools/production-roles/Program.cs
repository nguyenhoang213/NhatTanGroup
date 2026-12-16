using System.Data;
using System.Reflection;
using System.Runtime.Loader;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.AuthorizationV2;
using NhatTanHRM.Services.AuthorizationV2;
using NhatTanHRM.Services.AuthorizationV2.Endpoints;

namespace NhatTanHRM.ProductionRoleDeployment;

internal static class Program
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    private static readonly string[] Gaps = [
        "Scope is stored per account, not per role. No memberships or account scopes will be changed.",
        "OwnDepartment management schedules are unsupported by the current Schedule endpoint; no All/Branch fallback granted.",
        "There is no dedicated V2 business permission for reading global audit logs. Internal Control gets schedule history only.",
        "AttendanceClosing.View also permits related-user withdrawals; WorkReports.View/WorkManagement.View permit dashboard preference writes. These are withheld from strict read-only Internal Control; closing View is also withheld from the Executive preset.",
        "Employees.View exposes the existing employee view; no narrower accounting/IT projection permission exists.",
        "Initialization preserves existing roles; explicitly authorized --update-existing updates the eight named business roles while preserving role definitions, memberships and account scopes.",
        "No employee-profile export, business delete, biometric delete, payroll approval/release/payment or authorization administration grants are added. Schedules.Approve includes company-wide direct confirmation, so is not preset.",
        "Approving requests still requires the current workflow's assigned approver and business guards. Workflow configuration is unchanged."
    ];

    public static async Task<int> Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        try
        {
            RolePlan.Validate();
            if (args.SequenceEqual(["--self-test"])) { await OfflineChecks.RunAsync(); return 0; }
            if (args.SequenceEqual(["--plan"])) { Print(new { Roles = RolePlan.All, EndpointEvidence = RolePlan.All.SelectMany(p => p.Permissions).Distinct().Order().ToDictionary(c => c, RolePlan.EndpointEvidence), Gaps }); return 0; }
            if (args.Length == 2 && args[0] == "--check-web") { CheckDeployedAssembly(args[1]); Console.WriteLine("Web permission catalog and endpoint registry match; no database accessed."); return 0; }
            if (args.Length == 3 && args[0] == "--diagnose-local")
            {
                Require(OperatingSystem.IsWindows(), "Local diagnosis reads the existing Windows host configuration only.");
                using var host = JsonDocument.Parse(await File.ReadAllTextAsync(args[1]));
                var local = new SqlConnectionStringBuilder(host.RootElement.GetProperty("ConnectionStrings__DefaultConnection").GetString());
                Require(local.InitialCatalog == "HRM_DB", "Only existing HRM_DB is allowed for local read-only diagnosis.");
                await using var current = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(local.ConnectionString).Options, new HttpContextAccessor());
                return await DiagnoseCopy(current, args[2]);
            }
            var allowed = new[] { "--check", "--apply", "--diagnose-copy", "--web-root", "--backup-login", "--update-existing", "--allow-personal-defaults", "--exclude-internal-control" };
            for (var i = 0; i < args.Length; i++)
            {
                Require(allowed.Contains(args[i]), "Unknown option.");
                if (args[i] is "--web-root" or "--backup-login" or "--diagnose-copy") { Require(i + 1 < args.Length, "Missing option value."); i++; }
            }
            var apply = args.Contains("--apply");
            Require(new[] { "--check", "--apply", "--diagnose-copy" }.Count(args.Contains) == 1, "Use exactly one of --check, --apply or --diagnose-copy LOGIN.");
            Require(OperatingSystem.IsLinux(), "Database operations are allowed only on the Linux deployment. Use --self-test offline.");
            string? Option(string name) { var index = Array.IndexOf(args, name); return index < 0 ? null : args[index + 1]; }
            CheckDeployedAssembly(Option("--web-root") ?? "/opt/nhattangroup/hrm/web");
            var connectionText = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection");
            Require(!string.IsNullOrWhiteSpace(connectionText), "Missing deployed ConnectionStrings__DefaultConnection.");
            var builder = new SqlConnectionStringBuilder(connectionText);
            Require(builder.InitialCatalog == "HRM_DB", "Only HRM_DB is permitted.");
            Require(builder.DataSource is "tcp:127.0.0.1,1433" or "127.0.0.1,1433" or "localhost,1433" or "tcp:localhost,1433", "Expected deployed SQL Docker loopback connection.");
            builder.ApplicationName = "NhatTanHRM.ProductionBusinessRoles";
            await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(builder.ConnectionString).Options, new HttpContextAccessor());
            if (Option("--diagnose-copy") is { } login) return await DiagnoseCopy(db, login);
            // No host, startup, seed, migrations, devices or background services are invoked.
            Inspection initial;
            await using (var read = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable))
            {
                Require(!(await db.Database.GetPendingMigrationsAsync()).Any(), "The deployed schema has pending migrations; no automatic migration is permitted.");
                initial = await Inspect(db);
                await read.RollbackAsync();
            }
            Print(initial);
            if (args.Contains("--update-existing"))
                return await UpdateExisting(db, builder, initial, apply, Option("--backup-login"), args.Contains("--allow-personal-defaults"), args.Contains("--exclude-internal-control"));
            if (!apply) return initial.Blockers.Count == 0 ? 0 : 2;
            Require(initial.Blockers.Count == 0, "Preflight blocked. Nothing was changed; resolve the reported conflicts separately.");
            if (initial.Roles.All(r => r.Action != "Create")) { Print(new { RolesCreated = 0, Reason = "All requested roles already exist and were preserved." }); return 0; }
            var backupPath = await Backup(builder, Option("--backup-login"));
            await Apply(db, backupPath);
            return 0;
        }
        catch (Exception error)
        {
            // Never dump a SQL connection, server error payload, parameter or credential.
            Console.Error.WriteLine(error is SafeException ? error.Message : error is SqlException sql
                ? "SQL operation failed; error numbers: " + string.Join(',', sql.Errors.Cast<SqlError>().Select(e => e.Number).Distinct()) + ". Transaction rolled back if open."
                : "Operation failed (" + error.GetType().Name + "). Transaction rolled back if open; do not expose credentials when investigating.");
            return 1;
        }
    }

    internal static void Require(bool valid, string message) { if (!valid) throw new SafeException(message); }
    private static void Print(object value) => Console.WriteLine(JsonSerializer.Serialize(value, Json));

    private static void CheckDeployedAssembly(string root)
    {
        var path = Path.GetFullPath(Path.Combine(root, "NhatTanHRM.dll"));
        Require(File.Exists(path), "Deployed Web assembly was not found.");
        using var deployed = new DeployedContext(path);
        var assembly = deployed.LoadFromAssemblyPath(path);
        object Read(object value, string property) => value.GetType().GetProperty(property)!.GetValue(value)!;
        string Catalog(Assembly a)
        {
            var all = (System.Collections.IEnumerable)a.GetType(typeof(PermissionCatalogV2).FullName!)!.GetProperty("All")!.GetValue(null)!;
            return string.Join("\n", all.Cast<object>().Select(p => $"{Read(p, "Id")}|{Read(p, "Code")}|{Read(p, "Category")}|{Read(p, "ActionType")}|{string.Join(',', ((IEnumerable<string>)Read(p, "Dependencies")).Order())}").Order());
        }
        string Endpoints(Assembly a)
        {
            var type = a.GetType(typeof(EndpointRegistryV2).FullName!)!;
            var all = (System.Collections.IEnumerable)type.GetProperty("All")!.GetValue(null)!;
            return string.Join("\n", all.Cast<object>().Select(e => Read(e, "Key") + "|" + JsonSerializer.Serialize(type.GetMethod("Template")!.Invoke(null, [e]))).Order());
        }
        Require(Catalog(assembly) == Catalog(typeof(PermissionCatalogV2).Assembly), "Deployed permission catalog differs. Rebuild this tool against the deployed source first.");
        Require(Endpoints(assembly) == Endpoints(typeof(EndpointRegistryV2).Assembly), "Deployed endpoint registry differs. Rebuild this tool against the deployed source first.");
    }

    private static async Task<Inspection> Inspect(ApplicationDbContext db)
    {
        var blockers = new List<string>();
        var users = await db.Users.IgnoreQueryFilters().Select(u => u.Id).ToArrayAsync();
        var links = await db.UserRoles.AsNoTracking().ToArrayAsync();
        var roles = await db.Roles.AsNoTracking().ToArrayAsync();
        var metadata = await db.RoleMetadata.AsNoTracking().ToArrayAsync();
        var grants = await db.AuthV2RoleGrants.AsNoTracking().ToArrayAsync();
        var permissions = await db.AuthV2Permissions.AsNoTracking().ToArrayAsync();
        var dependencies = await db.AuthV2PermissionDependencies.AsNoTracking().ToArrayAsync();
        var defaults = await db.DefaultPermissions.AsNoTracking().Select(d => d.PermissionId).ToArrayAsync();
        var activeDefaults = permissions.Where(p => p.IsActive && p.DefaultEligible && defaults.Contains(p.Id)).Select(p => p.Code).ToArray();
        var states = await db.AuthV2SuperAdmin.AsNoTracking().ToArrayAsync();
        var superRole = roles.Where(r => r.NormalizedName == "SUPERADMIN").ToArray();
        var superLinks = links.Where(l => superRole.Any(r => r.Id == l.RoleId)).ToArray();
        if (superRole.Length != 1 || superLinks.Length != 1 || states.Length != 1 || states[0].Slot != 1 || states[0].UserId != superLinks.FirstOrDefault()?.UserId)
            blockers.Add("The protected SuperAdmin slot and single Identity membership are inconsistent. They will not be repaired automatically.");
        var actor = states.Length == 1 ? states[0].UserId : "";
        if (!await new AuthorizationEngineV2(new EfAuthorizationStoreV2(db)).IsSuperAdminAsync(actor)) blockers.Add("The unique SuperAdmin must be active, unlocked and valid.");
        var invalidMemberships = users.Where(id => links.Count(l => l.UserId == id) != 1).ToArray();
        if (invalidMemberships.Length != 0) blockers.Add($"{invalidMemberships.Length} accounts do not have exactly one role. No automatic assignment is allowed.");
        if (await db.AuthV2PolicyState.CountAsync(p => p.Slot == 1 && p.Version >= 1) != 1) blockers.Add("V2 policy state is missing or invalid.");
        var rows = new List<RoleResult>();
        foreach (var plan in RolePlan.All)
        {
            var matches = roles.Where(r => plan.Names.Contains(r.NormalizedName ?? "") || r.Name == plan.Name || metadata.Any(m => m.RoleId == r.Id && m.Code == plan.Code)).ToArray();
            if (matches.Length > 1) blockers.Add("Ambiguous existing role mapping: " + plan.Name);
            var existing = matches.FirstOrDefault();
            var selected = existing is null ? plan.Permissions : grants.Where(g => g.RoleId == existing.Id).Select(g => permissions.Single(p => p.Id == g.PermissionId).Code).Order().ToArray();
            var missing = plan.Permissions.Where(code => !permissions.Any(p => p.Code == code && p.IsActive && p.CodeNormalized == code.ToUpperInvariant() && (byte)p.Category == (byte)PermissionCatalogV2.Find(code)!.Category)).ToArray();
            if (existing is null && missing.Length > 0) blockers.Add(plan.Name + ": missing/inactive/mismatched catalog permissions: " + string.Join(',', missing));
            if (existing is null)
            {
                var inheritedOutsidePlan = activeDefaults.Except(plan.Permissions, StringComparer.Ordinal).ToArray();
                if (inheritedOutsidePlan.Length > 0) blockers.Add(plan.Name + ": global defaults would grant unrequested permissions: " + string.Join(',', inheritedOutsidePlan));
                foreach (var code in plan.Permissions)
                {
                    var permission = permissions.SingleOrDefault(p => p.Code == code);
                    if (permission is null) continue;
                    var extraDependencies = dependencies.Where(d => d.PermissionId == permission.Id)
                        .Select(d => permissions.Single(p => p.Id == d.RequiredPermissionId).Code).Except(plan.Permissions).ToArray();
                    if (extraDependencies.Length > 0) blockers.Add(plan.Name + ": database dependencies outside plan for " + code + ": " + string.Join(',', extraDependencies));
                }
            }
            rows.Add(new(plan.Name, existing?.Name, existing?.Id, existing is null ? "Create" : "PreserveExisting", plan.Scope.ToString(), selected.Length, selected, missing,
                plan.Permissions.Except(selected).ToArray(), existing is null ? 0 : links.Count(l => l.RoleId == existing.Id)));
        }
        return new(actor, rows, blockers, Gaps, roles.Length, users.Length, invalidMemberships.Length, activeDefaults);
    }

    private static async Task<string> Backup(SqlConnectionStringBuilder configured, string? login)
    {
        var builder = new SqlConnectionStringBuilder(configured.ConnectionString) { InitialCatalog = "master" };
        if (login is not null)
        {
            var deployedPassword = Environment.GetEnvironmentVariable("HRM_ROLE_BACKUP_SQL_PASSWORD");
            if (!string.IsNullOrEmpty(deployedPassword))
            {
                Require(OperatingSystem.IsLinux() && Environment.UserName == "root", "Deployed backup credential may only be supplied by the root operator on Linux.");
                builder.IntegratedSecurity = false; builder.UserID = login; builder.Password = deployedPassword;
                Environment.SetEnvironmentVariable("HRM_ROLE_BACKUP_SQL_PASSWORD", null);
            }
            else
            {
            Require(!Console.IsInputRedirected, "Backup password must be entered in a private interactive terminal.");
            Console.Write("Backup SQL login password (hidden): ");
            var password = new StringBuilder();
            while (true)
            {
                var key = Console.ReadKey(true);
                if (key.Key == ConsoleKey.Enter) break;
                if (key.Key == ConsoleKey.Backspace) { if (password.Length > 0) password.Length--; }
                else if (!char.IsControl(key.KeyChar)) password.Append(key.KeyChar);
            }
            Console.WriteLine();
            Require(password.Length > 0, "An empty backup password is not permitted.");
            builder.IntegratedSecurity = false; builder.UserID = login; builder.Password = password.ToString(); password.Clear();
            }
        }
        await using var connection = new SqlConnection(builder.ConnectionString);
        await connection.OpenAsync();
        await using var directoryCommand = new SqlCommand("SELECT CONVERT(nvarchar(4000),SERVERPROPERTY('InstanceDefaultDataPath'))", connection);
        var directory = (string?)await directoryCommand.ExecuteScalarAsync();
        Require(directory is not null && directory.StartsWith('/'), "Expected Linux SQL Server backup storage.");
        var path = directory!.TrimEnd('/') + "/HRM_DB-before-business-roles-" + DateTime.UtcNow.ToString("yyyyMMddTHHmmssZ") + "-" + Guid.NewGuid().ToString("N") + ".bak";
        // SQL Server Express does not support backup compression.
        await using var command = new SqlCommand("BACKUP DATABASE [HRM_DB] TO DISK=@path WITH COPY_ONLY, CHECKSUM; RESTORE VERIFYONLY FROM DISK=@path WITH CHECKSUM;", connection) { CommandTimeout = 1800 };
        command.Parameters.Add("@path", SqlDbType.NVarChar, 4000).Value = path;
        await command.ExecuteNonQueryAsync();
        Print(new { VerifiedBackupInsideSqlContainer = path, CopyOnly = true });
        return path;
    }

    private static async Task<int> UpdateExisting(ApplicationDbContext db, SqlConnectionStringBuilder connection, Inspection inspection,
        bool apply, string? backupLogin, bool allowPersonalDefaults, bool excludeInternalControl)
    {
        var plans = RolePlan.All.Where(p => !excludeInternalControl || p.Code != "NTG-INTERNAL-CONTROL").ToArray();
        async Task<List<string>> Validate(Inspection current)
        {
            var errors = current.Blockers.ToList();
            var permissions = await db.AuthV2Permissions.AsNoTracking().ToArrayAsync();
            var dependencies = await db.AuthV2PermissionDependencies.AsNoTracking().ToArrayAsync();
            foreach (var plan in plans)
            {
                var row = current.Roles.Single(r => r.Name == plan.Name);
                if (row.ExistingId is null) errors.Add("Expected existing role: " + plan.Name);
                if (row.MissingCatalogPermissions.Length > 0) errors.Add("Missing catalog permissions: " + plan.Name);
                foreach (var code in plan.Permissions)
                {
                    var permission = permissions.SingleOrDefault(p => p.Code == code);
                    if (permission is null) continue;
                    if (dependencies.Where(d => d.PermissionId == permission.Id)
                        .Any(d => !plan.Permissions.Contains(permissions.Single(p => p.Id == d.RequiredPermissionId).Code)))
                        errors.Add("Dependency outside plan: " + plan.Name + ": " + code);
                }
                foreach (var extra in current.EffectiveGlobalDefaults.Except(plan.Permissions))
                {
                    var personal = PermissionCatalogV2.Find(extra)?.Category == PermissionCategoryV2.Personal;
                    if (!personal || (plan.Code == "NTG-INTERNAL-CONTROL" && !allowPersonalDefaults))
                        errors.Add("Inherited permission outside role plan: " + plan.Name + ": " + extra);
                }
            }
            return errors;
        }
        var blockers = await Validate(inspection);
        var changes = plans.Select(p => new { p.Name, RoleId = inspection.Roles.Single(r => r.Name == p.Name).ExistingId,
            Added = p.Permissions.Except(inspection.Roles.Single(r => r.Name == p.Name).Permissions).ToArray(),
            Removed = inspection.Roles.Single(r => r.Name == p.Name).Permissions.Except(p.Permissions).ToArray(),
            ExpectedGrantCount = p.Permissions.Length, ScopeWhenAssigned = p.Scope.ToString() }).ToArray();
        Print(new { Mode = "UpdateExisting", Changes = changes, Blockers = blockers,
            PersonalDefaultsPreserved = true, InternalControlPersonalFunctionsAllowed = allowPersonalDefaults,
            InternalControlExcluded = excludeInternalControl });
        if (!apply) return blockers.Count == 0 ? 0 : 2;
        Require(blockers.Count == 0, "Existing role update blocked; no data changed.");
        if (changes.All(c => c.Added.Length == 0 && c.Removed.Length == 0))
        { Print(new { Committed = false, RolesUpdated = 0, Reason = "All selected roles already match." }); return 0; }
        var backupPath = await Backup(connection, backupLogin);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            await db.Database.ExecuteSqlRawAsync("SET LOCK_TIMEOUT 10000; DECLARE @result int; EXEC @result=sys.sp_getapplock @Resource=N'AuthorizationV2.Configuration', @LockMode=N'Exclusive', @LockOwner=N'Transaction', @LockTimeout=10000; IF @result<0 THROW 51081, 'Cannot serialize V2 configuration.', 1;");
            var before = await Inspect(db);
            Require((await Validate(before)).Count == 0, "Preflight changed; rolling back.");
            Require(JsonSerializer.Serialize(inspection.Roles) == JsonSerializer.Serialize(before.Roles), "Roles changed after review; run preflight again.");
            var preserved = await PreservedState(db);
            var effective = await EffectiveAccounts(db);
            var targetIds = changes.Select(c => c.RoleId!).ToArray();
            var untouchedIds = await db.Roles.Where(r => !targetIds.Contains(r.Id)).Select(r => r.Id).ToArrayAsync();
            var untouched = await RoleState(db, untouchedIds);
            var roleDefinitions = JsonSerializer.Serialize(new { Roles = await db.Roles.AsNoTracking().OrderBy(r => r.Id).ToArrayAsync(), Metadata = await db.RoleMetadata.AsNoTracking().OrderBy(r => r.RoleId).ToArrayAsync() });
            var policy = await db.AuthV2PolicyState.SingleAsync(p => p.Slot == 1);
            var updated = 0;
            foreach (var plan in plans)
            {
                var roleId = before.Roles.Single(r => r.Name == plan.Name).ExistingId!;
                var desired = await db.AuthV2Permissions.Where(p => plan.Permissions.Contains(p.Code)).Select(p => p.Id).ToArrayAsync();
                Require(desired.Length == plan.Permissions.Length, "Permission catalog changed.");
                var existing = await db.AuthV2RoleGrants.Where(g => g.RoleId == roleId).ToArrayAsync();
                var old = existing.Select(g => g.PermissionId).ToArray();
                if (old.Order().SequenceEqual(desired.Order())) continue;
                var now = DateTimeOffset.UtcNow;
                db.AuthV2RoleGrants.RemoveRange(existing.Where(g => !desired.Contains(g.PermissionId)));
                db.AuthV2RoleGrants.AddRange(desired.Except(old).Select(id => new RoleGrantV2 { RoleId = roleId, PermissionId = id, ActorUserId = before.Actor, UpdatedAt = now }));
                policy.Version = checked(policy.Version + 1); policy.ActorUserId = before.Actor; policy.UpdatedAt = now;
                db.AuthV2AuditLogs.Add(new AuthorizationAuditV2 { ActorUserId = before.Actor, EntityKey = "Role:" + roleId,
                    BeforeJson = JsonSerializer.Serialize(old.Order()), AfterJson = JsonSerializer.Serialize(desired.Order()),
                    Reason = "Cập nhật quyền nhóm đã tồn tại theo yêu cầu quản trị ngày 13/12/2026; giữ nguyên tài khoản, phạm vi và quyền mặc định toàn hệ thống.", PolicyVersion = policy.Version, CreatedAt = now });
                updated++;
            }
            await db.SaveChangesAsync();
            Require(preserved == await PreservedState(db), "Accounts, scopes, defaults or workflows changed; rolling back.");
            Require(untouched == await RoleState(db, untouchedIds), "A non-target role or SuperAdmin changed; rolling back.");
            Require(roleDefinitions == JsonSerializer.Serialize(new { Roles = await db.Roles.AsNoTracking().OrderBy(r => r.Id).ToArrayAsync(), Metadata = await db.RoleMetadata.AsNoTracking().OrderBy(r => r.RoleId).ToArrayAsync() }), "Role definitions changed; rolling back.");
            var effectiveAfter = await EffectiveAccounts(db);
            var effectiveChanges = CompareEffectiveAccounts(effective, effectiveAfter);
            Require(effectiveChanges.Lost == 0, "An existing account would lose effective permissions; rolling back.");
            var administration = new AuthorizationAdministrationV2(db, new AuthorizationConfigurationV2(db, new AuthorizationEngineV2(new EfAuthorizationStoreV2(db))));
            foreach (var plan in plans)
            {
                var id = before.Roles.Single(r => r.Name == plan.Name).ExistingId!;
                var actual = await (from g in db.AuthV2RoleGrants join p in db.AuthV2Permissions on g.PermissionId equals p.Id where g.RoleId == id select p.Code).ToArrayAsync();
                Require(actual.Order().SequenceEqual(plan.Permissions.Order()), "Role matrix mismatch.");
                var list = await administration.ListAsync("Roles", before.Roles.Single(r => r.Name == plan.Name).ExistingName!, 1, default);
                Require(list.Roles.Single(r => r.Id == id).Grants == plan.Permissions.Length, "Administration list count mismatch.");
            }
            await transaction.CommitAsync();
            Print(new { Committed = true, RolesUpdated = updated, RolesCreated = 0, Grants = plans.Select(p => new { p.Name, Count = p.Permissions.Length, ScopeWhenAssigned = p.Scope.ToString() }),
                MembershipsChanged = 0, AccountScopesChanged = 0, ExistingAccountsPermissionsLost = effectiveChanges.Lost,
                ExistingAccountsPermissionsAdded = effectiveChanges.Added,
                VerifiedBackupInsideSqlContainer = backupPath, InternalControlPersonalFunctionsAllowed = allowPersonalDefaults, InternalControlExcluded = excludeInternalControl });
            return 0;
        }
        catch { await transaction.RollbackAsync(); throw; }
    }

    private static (int Lost, int Added) CompareEffectiveAccounts(string before, string after)
    {
        var left = JsonSerializer.Deserialize<Dictionary<string, string>>(before)!;
        var right = JsonSerializer.Deserialize<Dictionary<string, string>>(after)!;
        Require(left.Keys.Order().SequenceEqual(right.Keys.Order()), "Account list changed.");
        static HashSet<string> Allowed(string value) => JsonDocument.Parse(value).RootElement.EnumerateArray()
            .Where(p => p.GetProperty("Allowed").GetBoolean()).Select(p => p.GetProperty("Code").GetString()!).ToHashSet(StringComparer.Ordinal);
        var lost = 0; var added = 0;
        foreach (var user in left.Keys)
        {
            var old = Allowed(left[user]); var current = Allowed(right[user]);
            lost += old.Except(current).Count(); added += current.Except(old).Count();
        }
        return (lost, added);
    }

    private static async Task<int> DiagnoseCopy(ApplicationDbContext db, string login)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.NormalizedUserName == login.ToUpperInvariant());
        Require(user is not null, "Login was not found in deployed HRM_DB.");
        var state = await new EfAuthorizationStoreV2(db).LoadAsync(user!.Id);
        Require(state is not null, "No V2 authorization state for this login.");
        var engine = new AuthorizationEngineV2(new Snapshot(state!));
        var entry = EndpointRegistryV2.Find("WorkSchedule", "CopyPeople", "GET")!;
        var args = new Dictionary<string, object?>();
        var resolution = await new EndpointResourceResolverV2(db).ResolveAsync(entry, args, state!.Account);
        resolution = await AuthorizationRuntimePolicyV2.ResolveAsync(db, entry, args, state, resolution, default);
        var decision = await new EndpointAuthorizationEvaluatorV2(engine).EvaluateAsync(user.Id, resolution, state.PolicyVersion);
        var details = new List<object>();
        foreach (var code in resolution.Permissions.Distinct())
        {
            var permission = await engine.CheckAsync(user.Id, code);
            details.Add(new { Code = code, permission.Allowed, permission.Reason, Source = permission.Source.ToString(), permission.MissingPermissions });
        }
        var memberships = await (from link in db.UserRoles.AsNoTracking() join role in db.Roles.AsNoTracking() on link.RoleId equals role.Id where link.UserId == user.Id select role.Name).ToArrayAsync();
        int? employeeChoices = null;
        string? queryFailure = null;
        if (decision.Allowed == true)
        {
            db.ConfigureAuthorizationScopeV2(state, "WorkSchedule", "CopyPeople");
            try
            {
                var controller = new NhatTanHRM.Controllers.WorkScheduleController(db, Microsoft.Extensions.Logging.Abstractions.NullLogger<NhatTanHRM.Controllers.WorkScheduleController>.Instance, null!, null!);
                var result = (JsonResult)await controller.CopyPeople(default);
                employeeChoices = ((System.Collections.IEnumerable)result.Value!).Cast<object>().Count();
            }
            catch (SqlException error) { queryFailure = "SqlException number " + error.Number; }
            catch (Exception error) { queryFailure = error.GetType().Name; }
        }
        await transaction.RollbackAsync();
        Print(new { Login = user.UserName, Roles = memberships, state.Account.RoleCount, state.Account.Active, state.Account.RoleActive,
            state.Account.VerifiedSuperAdmin, Scope = state.Scope?.Kind.ToString(), ScopeValid = state.Scope?.IsValid,
            Endpoint = entry.Key, decision.Allowed, decision.Reason, Required = details,
            AllowedScopeKinds = resolution.AllowedScopeKinds.Select(k => k.ToString()), EmployeeChoiceCount = employeeChoices, QueryFailure = queryFailure,
            Changed = false, Note = "Read-only diagnosis; no backup, grants, roles, account scope or services changed." });
        return decision.Allowed == true && queryFailure is null ? 0 : 2;
    }

    private static async Task Apply(ApplicationDbContext db, string backupPath)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            await db.Database.ExecuteSqlRawAsync("SET LOCK_TIMEOUT 10000; DECLARE @result int; EXEC @result=sys.sp_getapplock @Resource=N'AuthorizationV2.Configuration', @LockMode=N'Exclusive', @LockOwner=N'Transaction', @LockTimeout=10000; IF @result<0 THROW 51081, 'Cannot serialize V2 configuration.', 1;");
            var before = await Inspect(db);
            Require(before.Blockers.Count == 0, "Production data changed or preflight is blocked. Nothing will be committed.");
            var preserved = await PreservedState(db);
            var effectiveBefore = await EffectiveAccounts(db);
            var oldRoles = await db.Roles.AsNoTracking().Select(r => r.Id).ToArrayAsync();
            var oldRoleState = await RoleState(db, oldRoles);
            var policy = await db.AuthV2PolicyState.SingleAsync(p => p.Slot == 1);
            var newRows = new List<RoleResult>();
            foreach (var row in before.Roles.Where(r => r.Action == "Create"))
            {
                var plan = RolePlan.All.Single(p => p.Name == row.Name);
                var role = new IdentityRole(plan.Name) { Id = Guid.NewGuid().ToString(), ConcurrencyStamp = Guid.NewGuid().ToString() };
                role.NormalizedName = plan.Name.ToUpperInvariant();
                var now = DateTimeOffset.UtcNow;
                db.Roles.Add(role);
                db.RoleMetadata.Add(new RoleMetadata { RoleId = role.Id, Code = plan.Code, Description = plan.Description + " Phạm vi khi gán tài khoản: " + plan.Scope + ".", IsActive = true,
                    CreatedByUserId = before.Actor, UpdatedByUserId = before.Actor, CreatedAtUtc = now.UtcDateTime, UpdatedAtUtc = now.UtcDateTime });
                var ids = await db.AuthV2Permissions.Where(p => plan.Permissions.Contains(p.Code)).Select(p => p.Id).ToArrayAsync();
                Require(ids.Length == plan.Permissions.Length, "Permission catalog changed.");
                db.AuthV2RoleGrants.AddRange(ids.Select(id => new RoleGrantV2 { RoleId = role.Id, PermissionId = id, ActorUserId = before.Actor, UpdatedAt = now }));
                policy.Version = checked(policy.Version + 1); policy.ActorUserId = before.Actor; policy.UpdatedAt = now;
                db.AuthV2AuditLogs.Add(new AuthorizationAuditV2 { ActorUserId = before.Actor, EntityKey = "RoleDefinition:" + role.Id,
                    BeforeJson = "null", AfterJson = JsonSerializer.Serialize(new { role.Name, plan.Description, IsActive = true }),
                    Reason = "Khởi tạo nhóm nghiệp vụ theo yêu cầu quản trị; giữ nguyên tài khoản và nhóm đã tồn tại.", PolicyVersion = policy.Version, CreatedAt = now });
                db.AuthV2AuditLogs.Add(new AuthorizationAuditV2 { ActorUserId = before.Actor, EntityKey = "Role:" + role.Id,
                    BeforeJson = "[]", AfterJson = JsonSerializer.Serialize(ids.Order()),
                    Reason = "Quyền mặc định nhóm nghiệp vụ; không tự gán tài khoản; scope được cấu hình riêng khi gán.", PolicyVersion = policy.Version, CreatedAt = now });
                newRows.Add(row with { ExistingId = role.Id });
            }
            await db.SaveChangesAsync();
            Require(preserved == await PreservedState(db), "Existing accounts, memberships, scopes, defaults, overrides, catalog or workflows changed; rolling back.");
            Require(oldRoleState == await RoleState(db, oldRoles), "An existing role or grant changed; rolling back.");
            Require(effectiveBefore == await EffectiveAccounts(db), "Existing account effective permissions changed; rolling back.");
            // Exercise the exact administration queries used by the role list and matrix.
            var administration = new AuthorizationAdministrationV2(db, new AuthorizationConfigurationV2(db, new AuthorizationEngineV2(new EfAuthorizationStoreV2(db))));
            foreach (var row in newRows)
            {
                var roleList = await administration.ListAsync("Roles", row.Name, 1, default);
                var item = roleList.Roles.SingleOrDefault(r => r.Id == row.ExistingId);
                Require(item is not null && item.Active && item.Members == 0 && item.Grants == row.GrantCount, "Administration role list verification failed.");
                // EditorAsync owns its transaction, so validate its same grant projection in this transaction.
                var actual = await (from g in db.AuthV2RoleGrants join p in db.AuthV2Permissions on g.PermissionId equals p.Id where g.RoleId == row.ExistingId select p.Code).ToArrayAsync();
                Require(actual.Order().SequenceEqual(row.Permissions.Order()), "Role matrix verification failed.");
            }
            await transaction.CommitAsync();
            Print(new { Committed = true, RolesCreated = newRows.Count, NewRoles = newRows, ExistingRolesPreserved = oldRoles.Length,
                ExistingAccountsEffectivePermissionsUnchanged = true, MembershipsChanged = 0, AccountScopesChanged = 0, VerifiedBackupInsideSqlContainer = backupPath, Gaps });
        }
        catch { await transaction.RollbackAsync(); throw; }
    }

    private static async Task<string> EffectiveAccounts(ApplicationDbContext db)
    {
        var output = new SortedDictionary<string, string>();
        foreach (var user in await db.Users.IgnoreQueryFilters().Select(u => u.Id).ToArrayAsync())
        {
            var state = await new EfAuthorizationStoreV2(db).LoadAsync(user);
            var engine = new AuthorizationEngineV2(new Snapshot(state!));
            var decisions = new List<object>();
            foreach (var permission in PermissionCatalogV2.All)
            {
                var d = await engine.CheckAsync(user, permission.Code);
                decisions.Add(new { permission.Code, d.Allowed, d.Source, d.Scope, d.MissingPermissions });
            }
            output[user] = JsonSerializer.Serialize(decisions);
        }
        return JsonSerializer.Serialize(output);
    }

    private static async Task<string> PreservedState(ApplicationDbContext db)
    {
        var tables = new[] { "AspNetUsers", "AspNetUserRoles", "AspNetUserClaims", "AspNetRoleClaims", "AuthV2UserScopes", "AuthV2UserScopeBranches", "AuthV2UserOverrides", "DefaultPermissions", "AuthV2SuperAdmin", "AuthV2Permissions", "AuthV2PermissionDependencies", "ApprovalWorkflows", "ApprovalInstances", "ApprovalActionLogs" };
        // Kept only in process memory, never logged or written (AspNetUsers contains password hashes).
        var output = new Dictionary<string, string[]>();
        foreach (var table in tables)
        {
            var connection = db.Database.GetDbConnection();
            await using var command = connection.CreateCommand();
            command.Transaction = db.Database.CurrentTransaction!.GetDbTransaction();
            command.CommandText = "SELECT (SELECT rowdata.* FOR JSON PATH, WITHOUT_ARRAY_WRAPPER) FROM dbo.[" + table + "] AS rowdata";
            await using var reader = await command.ExecuteReaderAsync();
            var rows = new List<string>();
            while (await reader.ReadAsync()) rows.Add(reader.GetString(0));
            output[table] = rows.Order(StringComparer.Ordinal).ToArray();
        }
        return JsonSerializer.Serialize(output);
    }

    private static async Task<string> RoleState(ApplicationDbContext db, string[] ids) => JsonSerializer.Serialize(new {
        Roles = await db.Roles.AsNoTracking().Where(r => ids.Contains(r.Id)).OrderBy(r => r.Id).ToArrayAsync(),
        Metadata = await db.RoleMetadata.AsNoTracking().Where(r => ids.Contains(r.RoleId)).OrderBy(r => r.RoleId).ToArrayAsync(),
        Grants = await db.AuthV2RoleGrants.AsNoTracking().Where(r => ids.Contains(r.RoleId)).OrderBy(r => r.RoleId).ThenBy(r => r.PermissionId).ToArrayAsync()
    });

    internal sealed class Snapshot(AuthorizationStateV2 state) : IAuthorizationStoreV2
    { public Task<AuthorizationStateV2?> LoadAsync(string id, CancellationToken ct = default) => Task.FromResult<AuthorizationStateV2?>(state.Account.UserId == id ? state : null); }
    private sealed class SafeException(string message) : Exception(message);
    private sealed class DeployedContext(string path) : AssemblyLoadContext(true), IDisposable
    {
        private readonly AssemblyDependencyResolver resolver = new(path);
        protected override Assembly? Load(AssemblyName name) => resolver.ResolveAssemblyToPath(name) is { } file ? LoadFromAssemblyPath(file) : null;
        public void Dispose() => Unload();
    }
    private sealed record Inspection(string Actor, List<RoleResult> Roles, List<string> Blockers, string[] Gaps, int ExistingRoles, int Accounts, int InvalidMembershipAccounts, string[] EffectiveGlobalDefaults);
    private sealed record RoleResult(string Name, string? ExistingName, string? ExistingId, string Action, string ScopeWhenAssigned, int GrantCount, string[] Permissions, string[] MissingCatalogPermissions, string[] MissingFromExistingRole, int Members);
}
