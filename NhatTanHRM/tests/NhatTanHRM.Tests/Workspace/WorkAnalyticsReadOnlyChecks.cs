using System.Diagnostics;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;
using NhatTanHRM.Services.AuthorizationV2;

namespace NhatTanHRM.Tests.Workspace;

internal static class WorkAnalyticsReadOnlyChecks
{
    // Explicit opt-in. Existing HRM_DB data and SELECTs only; no host, writes or synthetic business records.
    public static async Task Run()
    {
        const string connection="Server=localhost;Database=HRM_DB;Integrated Security=True;TrustServerCertificate=True;Application Name=HRM ReadOnly Work Analytics;ApplicationIntent=ReadOnly";
        await using var discovery=new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection).Options,new HttpContextAccessor());
        var users=await discovery.Users.AsNoTracking().Where(u=>u.isActive && (u.EmployeeID==null || u.Employee!=null && u.Employee.isActive)).Select(u=>u.Id).ToArrayAsync();
        var samples=0;
        foreach(var user in users){
            var http=new HttpContextAccessor{HttpContext=new DefaultHttpContext()};http.HttpContext.User=new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier,user)],"ReadOnlyProbe"));
            http.HttpContext.Request.RouteValues["controller"]="WorkManagement";http.HttpContext.Request.RouteValues["action"]="Index";
            var metrics=new RequestPerformanceMetrics();
            await using var db=new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection).AddInterceptors(new RequestSqlInterceptor(metrics)).Options,http);
            var store=new RequestAuthorizationStoreV2(db);var engine=new AuthorizationEngineV2(store);
            if(!(await engine.CheckAsync(user,"WorkManagement.View")).Allowed)continue;
            var permissions=new PermissionService(db,http,null!,engine);var service=new WorkTaskAnalyticsService(db,permissions);
            var scope=await service.Scope(user,default);var allowed=WorkTaskAnalyticsQuery.Allowed(db,scope);
            var f=WorkTaskAnalyticsQuery.Normalize(new(){DatePreset="all"},DateTime.UtcNow);
            foreach(var tab in new[]{"overview","all","groups","employees"}){
                var start=metrics.QueryCount;var timer=Stopwatch.StartNew();
                var page=await service.Page(user,f with{Tab=tab},default);timer.Stop();
                if(scope.SystemWorkObserver && (!page.SystemObserver || page.CanExport))throw new Exception("Observer gained export capability or lost public-only marker");
                var count=await WorkTaskAnalyticsQuery.Apply(db,allowed,page.Filter).CountAsync();
                if(tab=="overview" && page.Layout.Shows("stats") && page.Summary.Total!=count)throw new Exception("Summary/list count mismatch");
                if(tab=="overview" && page.Layout.Shows("status") && page.Statuses.Sum(g=>g.Total)!=count)throw new Exception("Status/list count mismatch");
                if(tab=="overview" && page.Layout.Shows("branch") && page.Branches.Sum(g=>g.Total)!=count)throw new Exception("Branch/list count mismatch");
                if(tab=="all"){
                    if(page.Total!=count)throw new Exception("Paging count mismatch");
                    var permitted=await allowed.Select(t=>t.Id).ToArrayAsync();
                    void CheckRows(IEnumerable<WorkAnalyticsRow> rows){foreach(var r in rows){if(!permitted.Contains(r.Id))throw new Exception("Tree context leaked a task outside ACL/scope");if(scope.SystemWorkObserver && (r.CanEdit || r.CanCopy || r.CanChangeStatus || r.CanArchive))throw new Exception("Observer gained a business mutation capability");CheckRows(r.Children);}}
                    CheckRows(page.Rows);
                }
                if(tab=="overview" && page.Timeline.Count>0){
                    var point=page.Timeline.FirstOrDefault(p=>p.Created+p.Completed+p.Due>0)??page.Timeline[0];
                    foreach(var basis in new[]{"created","completed","due"}){
                        var drill=page.Filter with{DatePreset="custom",FromDate=point.From,ToDate=point.To,DateBasis=basis,Metric="all"};
                        var actual=await WorkTaskAnalyticsQuery.Apply(db,allowed,drill).CountAsync();var expected=basis=="created"?point.Created:basis=="completed"?point.Completed:point.Due;
                        if(actual!=expected)throw new Exception("Timeline event drilldown mismatch: "+basis);
                    }
                }
                if(db.ChangeTracker.HasChanges())throw new Exception("Analytics read changed business data");
                samples++;Console.WriteLine($"PASS real read-only management tab={tab} sql={metrics.QueryCount-start} elapsedMs={timer.Elapsed.TotalMilliseconds:F2} population={count}");
            }
        }
        Console.WriteLine($"Read-only work analytics samples: {samples}; no business writes.");
    }
}
