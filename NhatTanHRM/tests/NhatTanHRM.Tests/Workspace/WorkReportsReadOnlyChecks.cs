using System.Diagnostics;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Controllers;
using NhatTanHRM.Data;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;
using NhatTanHRM.Services.AuthorizationV2;

namespace NhatTanHRM.Tests.Workspace;

internal static class WorkReportsReadOnlyChecks
{
    public static async Task Run()
    {
        const string connection="Server=localhost;Database=HRM_DB;Integrated Security=True;TrustServerCertificate=True;Application Name=HRM ReadOnly Work Reports;ApplicationIntent=ReadOnly";
        await using var discovery=new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection).Options,new HttpContextAccessor());
        var users=await discovery.Users.AsNoTracking().Where(u=>u.isActive && u.Employee!=null && u.Employee.isActive).Select(u=>u.Id).ToArrayAsync();
        var samples=0;
        foreach(var user in users){
            var http=new HttpContextAccessor{HttpContext=new DefaultHttpContext()};http.HttpContext.User=new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier,user)],"ReadOnlyProbe"));
            http.HttpContext.Request.RouteValues["controller"]="WorkReports";http.HttpContext.Request.RouteValues["action"]="Index";
            var metrics=new RequestPerformanceMetrics();
            await using var db=new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection).AddInterceptors(new RequestSqlInterceptor(metrics)).Options,http);
            var engine=new AuthorizationEngineV2(new RequestAuthorizationStoreV2(db));var permissions=new PermissionService(db,http,null!,engine);
            using var suspension=db.SuspendAuthorizationScopeV2();
            var employee=await PersonalSpaceAccess.EmployeeIdAsync(db,http.HttpContext.User,default);if(employee==null)continue;
            foreach(var mode in new[]{"personal","management"}){
                if(!(await engine.CheckAsync(user,mode=="personal"?"PersonalWorkTasks.Report":"WorkReports.View")).Allowed || mode=="personal" && !await permissions.AllowsAsync(user,"PersonalWorkTasks.View",new(employee)))continue;
                var shared=await permissions.AllowsAsync(user,"PersonalWorkTasks.SharedView",new(employee));
                var allowed=WorkspaceReportQuery.Authorized(db,employee.Value,shared,false);
                if(mode=="personal")allowed=allowed.Where(WorkWorkspaceAccess.RelationPredicate(employee.Value,"all"));
                else allowed=WorkspaceReportQuery.Managed(db,(await permissions.GetScopeAsync(user,"WorkReports.View"))!);
                var f=WorkspaceReportQuery.Normalize(new(){Mode=mode,DatePreset="all"},DateTime.UtcNow);
                var facts=WorkspaceReportQuery.Filter(WorkspaceReportQuery.Facts(allowed,f),f);
                var expected=await WorkspaceReportQuery.Summary(facts).SingleOrDefaultAsync()??new();
                var population=facts.Select(t=>t.Id);var sharedMetrics=await WorkTaskAnalyticsQuery.Summary(allowed.Where(t=>population.Contains(t.Id)),f.AsOf!.Value).SingleOrDefaultAsync()??new();
                if(sharedMetrics.Total!=expected.Total || sharedMetrics.Completed!=expected.Completed || sharedMetrics.Overdue!=expected.Overdue || sharedMetrics.DueSoon!=expected.DueSoon || sharedMetrics.OnTime!=expected.OnTime || sharedMetrics.Late!=expected.Late)throw new Exception("Shared report/management metrics disagree on identical source and clock");
                var reviews=await WorkspaceReportQuery.Reviews(db,facts).SingleOrDefaultAsync()??new();
                var controller=new WorkReportsController(db,permissions,null!){ControllerContext=new ControllerContext{HttpContext=http.HttpContext},ViewData=new ViewDataDictionary(new EmptyModelMetadataProvider(),new ModelStateDictionary())};
                foreach(var tab in new[]{"overview","progress","results","details"}){
                    var before=metrics.QueryCount;var watch=Stopwatch.StartNew();
                    var result=await controller.Index(f with{Tab=tab});watch.Stop();
                    if(result is not ViewResult view || view.Model is not WorkspaceReportPage page)throw new Exception("Actual report controller denied an authorized source");
                    if(tab=="overview" && (page.Summary.Total!=expected.Total || page.Summary.Leaves!=expected.Leaves || page.Summary.OpenLeaves!=expected.OpenLeaves || page.Summary.AverageProgress!=expected.AverageProgress || page.Summary.Completed!=expected.Completed || page.Summary.Overdue!=expected.Overdue || page.Reviews.Submitted!=reviews.Submitted))throw new Exception("Overview changed legacy formulae");
                    if(tab=="progress" && (page.Summary.DueSoon!=expected.DueSoon || page.Summary.OnTime!=expected.OnTime || page.Summary.Late!=expected.Late || page.Summary.UnknownDeadline!=expected.UnknownDeadline || page.Summary.AverageMinutes!=expected.AverageMinutes || page.Summary.DurationSamples!=expected.DurationSamples))throw new Exception("Progress changed deadline/duration samples");
                    if(tab=="results" && (page.Reviews.Rated!=reviews.Rated || page.Reviews.AverageRating!=reviews.AverageRating || page.Reviews.Pending!=reviews.Pending || page.Reviews.Accepted!=reviews.Accepted || page.Reviews.Reworked!=reviews.Reworked || page.Summary.WithResult!=expected.WithResult || page.Reviews.UniqueSubmitted>page.Reviews.Submitted))throw new Exception("Results changed review/result semantics");
                    if(tab=="details" && (page.TaskCount!=expected.Total || page.Charts.Count!=0 || page.Tasks.Any(t=>!facts.Any(fact=>fact.Id==t.Id))))throw new Exception("Details leaked source or loaded hidden charts");
                    if(tab!="details" && page.Tasks.Count!=0)throw new Exception("Inactive detail tab loaded task rows");
                    if(db.ChangeTracker.HasChanges())throw new Exception("Report read mutated business data");
                    samples++;Console.WriteLine($"PASS report real source={mode} tab={tab} sql={metrics.QueryCount-before} elapsedMs={watch.Elapsed.TotalMilliseconds:F2} records={expected.Total}");
                }
                foreach(var basis in new[]{"created","completed"}){
                    var result=await controller.Index(WorkspaceReportQuery.Normalize(f with{DateBasis=basis,Tab="overview",Compare="month"},DateTime.UtcNow));
                    if(result is not ViewResult {Model:WorkspaceReportPage comparison} || comparison.Comparisons.Any(c=>c.Change.HasValue && !double.IsFinite(c.Change.Value)))throw new Exception("Invalid period comparison");
                    samples++;
                }
                var analytics=new WorkReportAnalysisService(db);var export=await analytics.Export(analytics.Query(allowed,f),f,default);
                if(export.Tasks.Count!=expected.Total || export.Summary.Total!=expected.Total)throw new Exception("Excel population mismatch");
                var workbook=WorkspaceReportExcel.Create(export);if(workbook.Length==0)throw new Exception("Empty report workbook");
                Console.WriteLine("PASS report Excel matches authorized existing rows; workbook checked in RAM only");
            }
        }
        if(samples==0)Console.WriteLine("SKIP: no existing active employee account with report permission; no grants/data were created.");
        Console.WriteLine($"Read-only report samples: {samples}; no business writes, migrations or fake records.");
    }
}
