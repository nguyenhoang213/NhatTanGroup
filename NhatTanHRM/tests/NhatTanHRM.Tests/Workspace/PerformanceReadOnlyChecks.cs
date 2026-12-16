using System.Diagnostics;
using System.Data.Common;
using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using NhatTanHRM.Data;
using NhatTanHRM.Controllers;
using NhatTanHRM.Models;
using NhatTanHRM.Services;
using NhatTanHRM.Services.AuthorizationV2;
using NhatTanHRM.Services.AuthorizationV2.Endpoints;

namespace NhatTanHRM.Tests.Workspace;

internal static class PerformanceReadOnlyChecks
{
    // Explicit opt-in: existing database only, SELECTs and read transactions; no host, login or SaveChanges.
    public static async Task RunAsync()
    {
        const string connection = "Server=localhost;Database=HRM_DB;Integrated Security=True;TrustServerCertificate=True;Application Name=HRM ReadOnly Performance;ApplicationIntent=ReadOnly";
        ApplicationDbContext Open(RequestPerformanceMetrics metrics) => new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(connection).AddInterceptors(new RequestSqlInterceptor(metrics)).Options, new HttpContextAccessor());
        await using var discovery = Open(new());
        var users = await discovery.Users.AsNoTracking().Select(u => u.Id).ToArrayAsync();
        var samples = new List<(string Mode, double Ms, int Count, double Sql, int Sample)>();
        var checkedUsers = 0;
        foreach (var user in users)
        {
            long[]? expected = null;
            for (var sample = 0; sample < 20; sample++)
            foreach (var legacy in new[] { true, false })
            {
                var metrics = new RequestPerformanceMetrics();
                await using var db = Open(metrics);
                var timer = Stopwatch.StartNew();
                long[] visible;
                if (legacy) visible = await LegacyAsync(db, user);
                else
                {
                    var inbox = new NotificationInbox(db, new RequestAuthorizationStoreV2(db));
                    var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, user)], "ReadOnlyProbe"));
                    visible = await (await inbox.ForUserAsync(principal, default)).Select(n => n.Id).ToArrayAsync();
                }
                Array.Sort(visible);
                if (sample == 0 && legacy) expected = visible;
                if (!visible.SequenceEqual(expected!)) throw new Exception("Notification visibility parity failed (account index " + checkedUsers + ").");
                // Include the actual header count/latest-10 shape without rendering a view.
                var query = db.Notifications.AsNoTracking().Where(n => n.UserId == user && n.DeletedAtUtc == null && visible.Contains(n.Id));
                _ = await query.CountAsync(n => n.ReadAtUtc == null);
                _ = await query.OrderByDescending(n => n.SentAtUtc).ThenByDescending(n => n.Id).Take(10).ToListAsync();
                timer.Stop();
                samples.Add((legacy ? "legacy" : "optimized", timer.Elapsed.TotalMilliseconds, metrics.QueryCount, metrics.SqlMilliseconds, sample));
            }
            checkedUsers++;
        }
        Console.WriteLine("READ ONLY notification parity accounts=" + checkedUsers + "; samples/account/mode=20; no HTTP/Razor measurements");
        foreach (var group in samples.GroupBy(s => s.Mode))
        {
            var ordered = group.Select(s => s.Ms).Order().ToArray();
            Console.WriteLine($"{group.Key}: n={ordered.Length} medianMs={ordered[ordered.Length / 2]:F2} p95Ms={ordered[(int)Math.Ceiling(ordered.Length * .95) - 1]:F2} sqlCountMin={group.Min(s => s.Count)} sqlCountMax={group.Max(s => s.Count)} medianSqlMs={group.Select(s => s.Sql).Order().ElementAt(group.Count()/2):F2}");
            var warm = group.Where(s => s.Sample > 0).OrderBy(s => s.Ms).ToArray();
            Console.WriteLine($"{group.Key} warm-after-first-per-account: n={warm.Length} medianMs={warm[warm.Length/2].Ms:F2} p95Ms={warm[(int)Math.Ceiling(warm.Length*.95)-1].Ms:F2}; first-observed-rangeMs={group.Where(s=>s.Sample==0).Min(s=>s.Ms):F2}..{group.Where(s=>s.Sample==0).Max(s=>s.Ms):F2}");
        }
    }

    public static async Task RunQueryChecksAsync()
    {
        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer("Server=localhost;Database=HRM_DB;Integrated Security=True;TrustServerCertificate=True;Application Name=HRM ReadOnly Query Checks;ApplicationIntent=ReadOnly").Options, new HttpContextAccessor());
        var employees = await db.Employees.AsNoTracking().Select(e => e.EmployeeID).ToArrayAsync();
        var checks = 0;
        foreach (var employee in employees)
        foreach (var shared in new[] {false, true})
        {
            var source = shared ? WorkWorkspaceAccess.Readable(db, employee) : WorkWorkspaceAccess.Personal(db, employee);
            var counts = await WorkTaskListQuery.TabCountsAsync(source, employee, default);
            foreach (var relation in counts.Keys)
            {
                var expected = await (relation == "all" ? source : source.Where(WorkWorkspaceAccess.RelationPredicate(employee, relation))).CountAsync();
                if (counts[relation] != expected) throw new Exception("Tab count parity failed: " + relation);
                checks++;
            }
            var counters = await WorkTaskListQuery.CountersAsync(source, DateTime.UtcNow, default);
            if (counters.Total != await source.CountAsync() || counters.Todo != await source.CountAsync(t => t.Status == WorkTaskStatus.Todo)) throw new Exception("Counter parity failed");
            var root = await source.Select(t => (int?)t.Id).FirstOrDefaultAsync();
            if (root.HasValue)
            {
                var descendantIds = WorkTaskTreeQuery.Descendants(source, root.Value);
                _ = await source.Where(t => descendantIds.Contains(t.Id)).Select(t => t.Id).ToArrayAsync();
                var roots = source.Where(t => t.Id == root.Value);
                var ancestorIds = WorkTaskTreeQuery.Ancestors(source, roots);
                _ = await source.Where(t => ancestorIds.Contains(t.Id)).Select(t => t.Id).ToArrayAsync();
                checks += 2;
            }
        }
        var schedules = await db.WorkSchedules.AsNoTracking().ToListAsync();
        foreach (var start in schedules.Select(s => s.WorkDate).Distinct().Take(30))
        {
            var end = start.AddDays(6);
            var expected = schedules.Where(s => s.WorkDate <= end &&
                (s.WorkDate >= start.AddDays(-6) || !s.IsDayOff && s.Configuration!.Contains(WorkScheduleRules.DispatchJson)) &&
                (s.WorkDate >= start || WorkScheduleRules.Intersects(s, start, end))).Select(s => s.Id).Order().ToArray();
            var actual = (await WorkScheduleRangeQuery.InRange(db, db.WorkSchedules.AsNoTracking(), start, end).Select(s => s.Id).ToArrayAsync()).Order().ToArray();
            if (!actual.SequenceEqual(expected)) throw new Exception("Schedule range parity failed");
            checks++;
        }
        foreach (var employee in employees)
        {
            var month = new DateOnly(2026, 12, 1); var first = month.AddDays(-6); var end = month.AddMonths(1).AddDays(6);
            var expected = schedules.Where(s => s.EmployeeId == employee && s.WorkDate < end &&
                (s.Status == WorkScheduleStatus.Published || s.Status == WorkScheduleStatus.Locked) &&
                (s.WorkDate >= first || !s.IsDayOff && s.Configuration!.Contains(WorkScheduleRules.DispatchJson)) &&
                (s.WorkDate >= first || WorkScheduleRules.Intersects(s, first, end.AddDays(-1)))).Select(s => s.Id).Order().ToArray();
            var actual = await new PersonalAttendanceReport(db).BuildAsync(employee, month, default);
            if (!actual.Schedules.Values.SelectMany(s => s).Select(s => s.Id).Order().SequenceEqual(expected)) throw new Exception("Personal attendance lookback parity failed");
            checks++;
        }
        foreach (var user in await db.Users.Select(u => u.Id).ToArrayAsync())
        {
            var state = await new EfAuthorizationStoreV2(db).LoadAsync(user);
            if (state is null) continue;
            var variants = new List<AuthorizationStateV2> { state };
            var all = state with { RoleGrants = state.Permissions.Keys.ToHashSet(StringComparer.Ordinal), Overrides = new Dictionary<string, NhatTanHRM.Models.AuthorizationV2.OverrideEffectV2>() };
            variants.Add(all);
            foreach (var permission in new[] { "PersonalNotifications.View", "PersonalLeave.View", "Leave.Approve", "Leave.Reject", "ProfileChanges.View", "PersonalWorkTasks.SharedView" })
                variants.Add(all with { Account = all.Account with { VerifiedSuperAdmin = false }, Overrides = new Dictionary<string, NhatTanHRM.Models.AuthorizationV2.OverrideEffectV2> { [permission] = NhatTanHRM.Models.AuthorizationV2.OverrideEffectV2.Deny } });
            foreach (var variant in variants)
            {
                var expected = (await LegacyAsync(db, user, variant)).Order().ToArray();
                var actual = (await (await NotificationVisibilityQuery.BuildAsync(db, variant, default)).Select(n => n.Id).ToArrayAsync()).Order().ToArray();
                if (!expected.SequenceEqual(actual)) throw new Exception("Notification policy variant parity failed");
                checks++;
            }
        }
        Console.WriteLine("PASS read-only SQL translation and parity checks=" + checks);
    }

    public static async Task RunControllerChecksAsync()
    {
        const string connection = "Server=localhost;Database=HRM_DB;Integrated Security=True;TrustServerCertificate=True;Application Name=HRM ReadOnly Controller Checks;ApplicationIntent=ReadOnly";
        await using var discovery = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection).Options, new HttpContextAccessor());
        var users = await discovery.Users.AsNoTracking().Select(u => u.Id).ToArrayAsync();
        var checkedActions = 0;
        foreach (var user in users)
        {
            var metrics = new RequestPerformanceMetrics();
            var timeline = new CommandDurations();
            var http = new HttpContextAccessor { HttpContext = new DefaultHttpContext() };
            http.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, user)], "ReadOnlyProbe"));
            http.HttpContext.Request.RouteValues["controller"] = "MyWork";
            http.HttpContext.Request.RouteValues["action"] = "Index";
            await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection)
                .AddInterceptors(new RequestSqlInterceptor(metrics), timeline).Options, http);
            var store = new RequestAuthorizationStoreV2(db);
            var engine = new AuthorizationEngineV2(store);
            if (!(await engine.CheckAsync(user, "PersonalWorkTasks.View")).Allowed) continue;
            var state = (await store.LoadAsync(user))!;
            var firstCount = metrics.QueryCount;
            if (!ReferenceEquals(state, await store.LoadAsync(user)) || metrics.QueryCount != firstCount) throw new Exception("Request authorization cache reloads SQL");
            db.ConfigureAuthorizationScopeV2(state, "MyWork", "Index");
            var controller = new MyWorkController(db, new PermissionService(db, http, null!, engine), null!) {
                ControllerContext = new ControllerContext { HttpContext = http.HttpContext },
                ViewData = new ViewDataDictionary(new EmptyModelMetadataProvider(), new ModelStateDictionary())
            };
            // This materialization probe calls actions directly, outside MVC routing.
            controller.Url = new ProbeUrlHelper(controller.ControllerContext);
            var timer = Stopwatch.StartNew();
            var result = await controller.Index(ct: default);
            timer.Stop();
            if (result is not ViewResult view || view.Model is not NhatTanHRM.Models.ViewModels.MyWorkViewModel model) throw new Exception("MyWork Index failed");
            Console.WriteLine($"MyWork.Index action-only sample={checkedActions} sqlCountIncludingSnapshot={metrics.QueryCount} sqlMs={metrics.SqlMilliseconds:F2} actionMs={timer.Elapsed.TotalMilliseconds:F2} visibleRows={model.Tasks.Count}");
            foreach (var command in timeline.Commands.OrderByDescending(c => c.Ms).Take(3))
                Console.WriteLine($"  SQL category={command.Table} chars={command.Length} durationMs={command.Ms:F2}");
            checkedActions++;
            var task = model.Tasks.FirstOrDefault();
            foreach (var emptyView in new[] { "list", "calendar" })
            {
                var emptyResult = await controller.Index(view: emptyView, keyword: "performance-empty-" + Guid.NewGuid().ToString("N"), ct: default);
                if (emptyResult is not ViewResult { Model: NhatTanHRM.Models.ViewModels.MyWorkViewModel emptyModel }
                    || emptyModel.Total != 0 || emptyModel.Counters.Total != 0 || emptyModel.Tasks.Count != 0
                    || (int)controller.ViewData["UngroupedCount"]! != 0)
                    throw new Exception("Empty filtered MyWork " + emptyView + " must preserve zero totals");
                checkedActions++;
            }
            var unknownTab = await controller.Index(tab: "unknown-performance-tab", ct: default);
            if (unknownTab is not ViewResult { Model: NhatTanHRM.Models.ViewModels.MyWorkViewModel })
                throw new Exception("Unknown MyWork tab must preserve existing fallback");
            checkedActions++;
            if (task is not null)
            {
                http.HttpContext.Request.RouteValues["action"] = "Details";
                var detail = await controller.Details(task.Id, default);
                if (detail is not ViewResult { Model: WorkTask }) throw new Exception("MyWork Details failed");
                checkedActions++;
            }
            if (!(await engine.CheckAsync(user, "Employees.View")).Allowed) continue;
            db.ConfigureAuthorizationScopeV2(state, "Employee", "Index");
            var addressService = new AdministrativeAddressService(Path.GetFullPath("src/NhatTanHRM.Web/Data/AdministrativeAddress"), Microsoft.Extensions.Logging.Abstractions.NullLogger<AdministrativeAddressService>.Instance);
            var employees = new EmployeeController(db, addressService, new AdministrativeAddressPersistence(addressService)) { ControllerContext = new ControllerContext { HttpContext = http.HttpContext },
                ViewData = new ViewDataDictionary(new EmptyModelMetadataProvider(), new ModelStateDictionary()) };
            foreach (var size in new[] {25, 50, 100, 75})
            {
                var page = await employees.Index(page: int.MaxValue, pageSize: size);
                if (page is not ViewResult { Model: IEnumerable<Employee> rows } || rows.Count() > (size == 75 ? 25 : size)) throw new Exception("Employee paging failed");
                var info = (NhatTanHRM.Models.ViewModels.PageInfo)employees.ViewData["Pagination"]!;
                if (info.Page != info.Pages || info.PageSize != (size == 75 ? 25 : size)) throw new Exception("Paging bounds failed");
                checkedActions++;
            }
        }
        Console.WriteLine("PASS read-only controller/materialization checks=" + checkedActions + "; controllers called after explicit V2 scope setup; no HTTP authentication/Razor/POST tested.");
    }

    private static async Task<long[]> LegacyAsync(ApplicationDbContext db, string user, AuthorizationStateV2? suppliedState = null)
    {
        var state = suppliedState ?? await new EfAuthorizationStoreV2(db).LoadAsync(user);
        if (state is null) return [];
        var engine = new AuthorizationEngineV2(new Snapshot(state));
        if (!(await engine.CheckAsync(user, "PersonalNotifications.View")).Allowed) return [];
        var ids = await db.Notifications.AsNoTracking().Where(n => n.UserId == user && n.DeletedAtUtc == null).Select(n => n.Id).ToArrayAsync();
        var allowed = new List<long>();
        var entry = EndpointRegistryV2.Find("Notifications", "Open", "POST")!;
        foreach (var id in ids)
        {
            var rule = await new EndpointResourceResolverV2(db).ResolveAsync(entry, new Dictionary<string, object?> { ["id"] = id }, state.Account);
            rule = rule with { Permissions = rule.Permissions.Where(c => c != "PersonalNotifications.Edit").ToArray() };
            if ((await new EndpointAuthorizationEvaluatorV2(engine).EvaluateAsync(user, rule, state.PolicyVersion)).Allowed == true) allowed.Add(id);
        }
        return allowed.ToArray();
    }

    private sealed class ProbeUrlHelper(ActionContext context) : IUrlHelper
    {
        public ActionContext ActionContext => context;
        public string? Action(Microsoft.AspNetCore.Mvc.Routing.UrlActionContext action) => "/" + action.Controller + "/" + action.Action;
        public string? Content(string? path) => path;
        public bool IsLocalUrl(string? url) => url?.StartsWith('/') == true;
        public string? Link(string? routeName, object? values) => null;
        public string? RouteUrl(Microsoft.AspNetCore.Mvc.Routing.UrlRouteContext route) => null;
    }

    private sealed class Snapshot(AuthorizationStateV2 state) : IAuthorizationStoreV2
    {
        public Task<AuthorizationStateV2?> LoadAsync(string userId, CancellationToken ct = default) => Task.FromResult<AuthorizationStateV2?>(userId == state.Account.UserId ? state : null);
    }

    private sealed class CommandDurations : DbCommandInterceptor
    {
        public List<(string Table, int Length, double Ms)> Commands { get; } = [];
        public override ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData data,
            DbDataReader result, CancellationToken cancellationToken = default)
        {
            var table = Regex.Match(command.CommandText, @"FROM \[([a-zA-Z0-9_]+)\]").Groups[1].Value;
            Commands.Add((table, command.CommandText.Length, data.Duration.TotalMilliseconds));
            return ValueTask.FromResult(result);
        }
    }
}
