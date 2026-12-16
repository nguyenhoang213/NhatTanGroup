using System.Diagnostics;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NhatTanHRM.Data;
using NhatTanHRM.Services;
using NhatTanHRM.Services.AuthorizationV2;

namespace NhatTanHRM.Tests.Workspace;

internal static class DashboardReadOnlyChecks
{
    // Explicit opt-in, existing data only. No host, login, SaveChanges, seeding or business commands.
    public static async Task Run()
    {
        const string connection="Server=localhost;Database=HRM_DB;Integrated Security=True;TrustServerCertificate=True;Application Name=HRM ReadOnly Dashboard Checks;ApplicationIntent=ReadOnly";
        await using var discovery=new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection).Options,new HttpContextAccessor());
        var users=await discovery.Users.AsNoTracking().Where(u=>u.isActive && u.Employee!=null && u.Employee.isActive).Select(u=>u.Id).ToArrayAsync();
        var count=0;
        foreach(var user in users){
            var http=new HttpContextAccessor{HttpContext=new DefaultHttpContext()};
            http.HttpContext.User=new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier,user)],"ReadOnlyProbe"));
            var metrics=new RequestPerformanceMetrics();
            await using var db=new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection).AddInterceptors(new RequestSqlInterceptor(metrics)).Options,http);
            var store=new RequestAuthorizationStoreV2(db);var engine=new AuthorizationEngineV2(store);
            if(!(await engine.CheckAsync(user,"PersonalDashboard.View")).Allowed)continue;
            db.ConfigureAuthorizationScopeV2((await store.LoadAsync(user))!,"Home","Index");
            var permissions=new PermissionService(db,http,null!,engine);
            var service=new DashboardService(db,new NotificationInbox(db,store),NullLogger<DashboardService>.Instance,permissions);
            var timer=Stopwatch.StartNew();
            var model=await service.GetAsync(http.HttpContext.User,null,default);
            timer.Stop();
            if(model?.Personal==null || model.Personal.Requests.Any(r=>r.Status!="Pending" || r.Id<=0))throw new Exception("Personal dashboard pending requests failed");
            if(db.ChangeTracker.HasChanges())throw new Exception("Read-only dashboard attempted to modify tracked data");
            count++;
            Console.WriteLine($"PASS existing employee dashboard sample={count} requests={model.Personal.Requests.Count} sqlCount={metrics.QueryCount} elapsedMs={timer.Elapsed.TotalMilliseconds:F2}");
        }
        Console.WriteLine($"Read-only existing employee dashboards checked: {count}; no business writes.");
    }
}
