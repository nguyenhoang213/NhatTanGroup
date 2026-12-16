using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;
using NhatTanHRM.Services.AuthorizationV2;
using NhatTanHRM.Services.AuthorizationV2.Endpoints;
using ClosedXML.Excel;
using Microsoft.Extensions.Configuration;
using NhatTanHRM.Models.AuthorizationV2;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using System.Linq.Expressions;

namespace NhatTanHRM.Tests.Workspace;

static class WorkspaceReportChecks
{
    public static async Task Run(ApplicationDbContext db,Action<string,bool> check)
    {
        var now=new DateTime(2026,12,5,4,0,0,DateTimeKind.Utc);
        var f=WorkspaceReportQuery.Normalize(new(){Mode="personal",From=new(2026,12,1),To=new(2026,12,5)},now);
        check("Report normalizes date and UTC snapshot",f.AsOf==now && f.DateBasis=="created");
        foreach(var invalid in new WorkspaceReportFilter[]{new(){Mode="unknown"},new(){Mode="workspace"},new(){Metric="sql"},new(){Dimension="name"},new(){Page=0},new(){WorkspaceId=-1},new(){Status=(WorkTaskStatus)90},new(){Priority=(WorkTaskPriority)90},new(){From=new(2026,12,5),To=new(2026,12,4)},new(){AsOf=now.AddDays(-2)}}){
            var rejected=false;try{WorkspaceReportQuery.Normalize(invalid,now);}catch(RequestRuleException){rejected=true;}check("Invalid report filter refused "+invalid,rejected);
        }
        var allowed=WorkspaceReportQuery.Authorized(db,2,true,false).Where(WorkWorkspaceAccess.RelationPredicate(2,"all"));
        var facts=WorkspaceReportQuery.Facts(allowed,f);
        var filtered=WorkspaceReportQuery.Filter(facts,f);
        var sql=WorkspaceReportQuery.Summary(filtered).ToQueryString();
        check("SQL report aggregation retains source membership/privacy and conditional aggregates",sql.Contains("WorkWorkspaceMembers") && sql.Contains("Privacy") && sql.Contains("COUNT(") && sql.Contains("AVG(") && sql.Contains("EXISTS"));
        check("SQL report uses snapshot deadline and UTC elapsed time",sql.Contains("CompletedDueAt") && sql.Contains("DATEDIFF(minute") && sql.Contains("DATEADD(hour"));
        Directory.CreateDirectory("artifacts/workspace-phase8");await File.WriteAllTextAsync("artifacts/workspace-phase8/report-summary.sql",sql);
        foreach(var dimension in new[]{"employee","workspace","group","status","priority"}){
            var groupSql=WorkspaceReportQuery.Groups(filtered,dimension).OrderBy(g=>g.Id).Skip(25).Take(25).ToQueryString();
            check("Report group aggregates in SQL by ID and pages "+dimension,groupSql.Contains("GROUP BY") && groupSql.Contains("OFFSET") && groupSql.Contains("COUNT("));
            await File.WriteAllTextAsync("artifacts/workspace-phase8/report-"+dimension+".sql",groupSql);
        }
        foreach(var metric in new[]{"all","leaves","openLeaves","completed","overdue","dueSoon","onTime","late","unknown","duration","result","reviewed","accepted","reworked","pendingReview","rated"}){
            var metricSql=WorkspaceReportQuery.Metric(db,filtered,metric).OrderBy(t=>t.Id).Skip(25).Take(25).ToQueryString();
            check("Drilldown retains ACL before paging "+metric,metricSql.Contains("WorkWorkspaceMembers") && metricSql.Contains("OFFSET"));
        }
        check("Review aggregation translates with authorized task IDs",WorkspaceReportQuery.Reviews(db,filtered).ToQueryString().Contains("WorkTaskReviews"));
        check("Export capability applied before projection",WorkspaceReportQuery.Authorized(db,2,true,true).ToQueryString().Contains("MembersCanExport"));
        check("Missing SharedView restricts all report paths to personal origin",WorkspaceReportQuery.Authorized(db,2,false,false).ToQueryString().Contains("[WorkspaceId] IS NULL"));
        var records=new[]{
            new WorkspaceReportFact{Id=1,EmployeeId=2,EmployeeName="Same",WorkspaceId=10,WorkspaceName="Same",Progress=90,Leaf=false,Status=WorkTaskStatus.InProgress},
            new WorkspaceReportFact{Id=2,EmployeeId=2,EmployeeName="Same",WorkspaceId=10,WorkspaceName="Same",Progress=50,Leaf=true,Status=WorkTaskStatus.InProgress,Overdue=true},
            new WorkspaceReportFact{Id=3,EmployeeId=3,EmployeeName="Same",WorkspaceId=11,WorkspaceName="Same",Progress=100,Leaf=true,Status=WorkTaskStatus.Completed,OnTime=true,DurationMinutes=120,Result="Done"},
            new WorkspaceReportFact{Id=4,EmployeeId=3,EmployeeName="Same",WorkspaceId=11,WorkspaceName="Same",Progress=100,Leaf=true,Status=WorkTaskStatus.Completed,Late=true,DurationMinutes=240},
            new WorkspaceReportFact{Id=5,EmployeeId=3,EmployeeName="Same",Progress=100,Leaf=true,Status=WorkTaskStatus.Completed},
        }.AsQueryable();
        var summary=WorkspaceReportQuery.Summary(records).Single();
        check("Record count and leaf workload stay distinct",summary.Total==5 && summary.Leaves==4 && summary.OpenLeaves==1 && summary.AverageProgress==87.5m);
        check("On-time/late/unknown disjoint and elapsed sample denominator explicit",summary.Completed==3 && summary.OnTime==1 && summary.Late==1 && summary.UnknownDeadline==1 && summary.DurationSamples==2 && summary.AverageMinutes==180);
        check("Same employee names never merge IDs",WorkspaceReportQuery.Groups(records,"employee").Count()==2);
        check("Same workspace names never merge IDs",WorkspaceReportQuery.Groups(records,"workspace").Count()==3);
        foreach(var pair in new[]{("all",5),("leaves",4),("openLeaves",1),("completed",3),("overdue",1),("onTime",1),("late",1),("unknown",1),("duration",2),("result",1)})
            check("Metric drilldown matches summary "+pair.Item1,WorkspaceReportQuery.Metric(db,records,pair.Item1).Count()==pair.Item2);
        var timeRows=new[]{new WorkspaceReportFact{Id=1,CreatedAtUtc=new(2026,11,30,17,0,0)},new WorkspaceReportFact{Id=2,CreatedAtUtc=new(2026,12,5,16,59,59)},new WorkspaceReportFact{Id=3,CreatedAtUtc=new(2026,12,5,17,0,0)}}.AsQueryable();
        check("Inclusive Vietnam date endpoints map to half-open UTC range",WorkspaceReportQuery.Filter(timeRows,f).Select(t=>t.Id).SequenceEqual(new[]{1,2}));
        var scope=new PermissionScopeSnapshot(false,false, new HashSet<int>(),new HashSet<int>{8},false,false,new HashSet<int>(),new HashSet<int>()){OwnBranchId=7};
        var scoped=new[]{new WorkTask{Id=1,BranchId=7,DepartmentId=8},new WorkTask{Id=2,BranchId=9,DepartmentId=8}}.AsQueryable();
        check("Department scope also checks branch pair",WorkspaceReportQuery.Scope(scoped,scope).Select(t=>t.Id).SequenceEqual(new[]{1}));
        var malicious=new[]{"=HYPERLINK(\"https://invalid.invalid\")","+SUM(1,2)","-2+3","@SUM(A1)","<img src=x>","\t=1+1"};
        var exportRows=malicious.Select((value,i)=>new WorkspaceReportFact{Id=i+1,Code=value,Title=value,EmployeeName=value,WorkspaceName=value,GroupName=value,Result=value}).ToList();
        var bytes=WorkspaceReportExcel.Create(f,summary,new(),[],exportRows);
        using(var book=new XLWorkbook(new MemoryStream(bytes))){
            check("Excel has overview, grouping and task sheets",book.Worksheets.Count==3);
            for(var i=0;i<malicious.Length;i++)check("Excel business text cannot become formula "+i,!book.Worksheet("Công việc").Cell(i+2,1).HasFormula && book.Worksheet("Công việc").Cell(i+2,1).GetString()==malicious[i]);
            check("Excel has no formulas or hyperlinks anywhere",book.Worksheets.All(ws=>ws.CellsUsed().All(c=>!c.HasFormula && !c.HasHyperlink)));
        }
        await File.WriteAllBytesAsync("artifacts/workspace-phase8/report-fixture.xlsx",bytes);
        check("Append-only report/export IDs",PermissionCatalogV2.Find("PersonalWorkTasks.Report")!.Id==172 && PermissionCatalogV2.Find("PersonalWorkTasks.Export")!.Id==173 && PermissionCatalogV2.Find("WorkReports.Export")!.Id==174);
        check("Export depends on personal report and view",PermissionCatalogV2.Find("PersonalWorkTasks.Export")!.Dependencies.Contains("PersonalWorkTasks.Report") && PermissionCatalogV2.Find("PersonalWorkTasks.Export")!.Dependencies.Contains("PersonalWorkTasks.View"));
        check("Report and library registry exact discovery",EndpointRegistryV2.All.Select(e=>e.Key).Order().SequenceEqual(EndpointRegistryV2.DiscoverMvcDeclarations().Order()));
        foreach (var action in new[] { "LockEditing", "UnlockEditing" })
            check("Attendance edit lock POST is registered: " + action, EndpointRegistryV2.Find("AttendanceClosing",action,"POST") != null);
        var workspace=new WorkWorkspace{Id=10,OwnerEmployeeId=1,Members=[new(){EmployeeId=2,Role=WorkWorkspaceRole.Manager},new(){EmployeeId=3}],Settings=new(){MembersCanViewReports=true,MembersCanExport=false}};
        var employee=new Employee{EmployeeID=3,EmployeeCode="E3",FirstName="A",LastName="B"};
        var parent=new WorkTask{Id=40,WorkspaceId=10,Workspace=workspace,AssignedToEmployeeId=3,CreatedByEmployeeId=3,Privacy=WorkTaskPrivacy.Public,AssignedToEmployee=employee,CreatedAtUtc=now.AddHours(-3)};
        var child=new WorkTask{Id=41,ParentTaskId=40,WorkspaceId=10,Workspace=workspace,AssignedToEmployeeId=3,CreatedByEmployeeId=3,Privacy=WorkTaskPrivacy.Private,AssignedToEmployee=employee,CreatedAtUtc=now.AddHours(-3),DueAt=now.AddHours(6)};
        parent.Children.Add(child);
        foreach(var actor in new[]{1,2,3,9}){
            var q=new[]{parent,child}.AsQueryable().Where(WorkWorkspaceAccess.ReadPredicate(actor));
            var factQuery=WorkspaceReportQuery.Facts(q,f);
            var actual=factQuery.Provider.CreateQuery<WorkspaceReportFact>(new LocalDateDiff().Visit(factQuery.Expression)!).ToList();
            check("Report rows and leaves conceal private child for actor "+actor,actual.Count==(actor==9?0:actor==3?2:1) && (actor==9 || actual.Single(t=>t.Id==40).Leaf==(actor!=3)));
        }
        child.Participants=[new(){EmployeeId=3},new(){EmployeeId=3,Role=WorkTaskParticipantRole.Follower}];
        var related=new[]{parent,child}.AsQueryable().Where(WorkWorkspaceAccess.ReadPredicate(3)).Where(WorkWorkspaceAccess.RelationPredicate(3,"all"));
        check("Multiple relationships do not duplicate task IDs",related.Count()==2);
        workspace.Members.Single(m=>m.EmployeeId==3).IsActive=false;
        check("Revocation removes report and export source despite retained roles and overlays",!related.Any());workspace.Members.Single(m=>m.EmployeeId==3).IsActive=true;
        check("Member export requires both report and export capabilities",!WorkWorkspaceConfigurationPolicy.Allows(workspace,3,"Export"));
        workspace.Settings.MembersCanExport=true;check("Member can use implemented export capability",WorkWorkspaceConfigurationPolicy.Allows(workspace,3,"Export"));
        workspace.Settings.MembersCanViewReports=false;check("Export capability never bypasses report capability",!WorkWorkspaceConfigurationPolicy.Allows(workspace,3,"Export"));
        child.Status=WorkTaskStatus.Completed;child.CompletedAt=now;child.CompletedDueAt=now.AddHours(7);child.DueAt=now.AddYears(1);
        WorkspaceReportFact Current(){var q=WorkspaceReportQuery.Facts(new[]{child}.AsQueryable(),f);return q.Provider.CreateQuery<WorkspaceReportFact>(new LocalDateDiff().Visit(q.Expression)!).Single();}
        var current=Current();check("Completion exact deadline is on time using snapshot rather than edited due date",current.OnTime && !current.Late && current.DurationMinutes==180);
        child.CompletedDueAt=now.AddHours(7).AddTicks(-1);current=Current();check("One tick late remains late",!current.OnTime && current.Late);
        child.CompletedDueAt=null;current=Current();check("Legacy missing deadline snapshot never uses current DueAt",!current.OnTime && !current.Late);
        child.Status=WorkTaskStatus.InProgress;current=Current();check("Reopened task is excluded from current completion and duration even with stale facts",!current.OnTime && !current.Late && current.DurationMinutes==null);
        child.Status=WorkTaskStatus.Completed;child.CompletedAt=child.CreatedAtUtc.AddTicks(-1);check("Invalid negative handling time excluded",Current().DurationMinutes==null);
        child.Status=WorkTaskStatus.InProgress;child.DueAt=now.AddHours(7);current=Current();check("Due window boundary uses Vietnam time and excludes no-deadline",current.DueSoon && !current.Overdue);
        child.DueAt=now.AddHours(7).AddTicks(-1);current=Current();check("Past deadline enters overdue only",current.Overdue && !current.DueSoon);
        child.DueAt=null;current=Current();check("No deadline excluded from due and overdue",!current.Overdue && !current.DueSoon);
        child.Group=new(){Id=7,WorkspaceId=99,Name="Hidden other source"};child.WorkGroupId=7;current=Current();check("Inconsistent legacy group cannot expose another source name",current.GroupId==null && current.GroupName=="Chưa phân nhóm");
        var assembly=db.GetService<IMigrationsAssembly>();var migrationId=assembly.Migrations.Keys.Single(k=>k.EndsWith("_AddWorkspaceReports"));var migration=assembly.CreateMigration(assembly.Migrations[migrationId],db.Database.ProviderName!);
        check("Report migration only appends permission and dependency metadata",migration.UpOperations.All(o=>o is InsertDataOperation i && i.Table is "AuthV2Permissions" or "AuthV2PermissionDependencies"));
        var seeds=db.GetService<Microsoft.EntityFrameworkCore.Metadata.IDesignTimeModel>().Model.FindEntityType(typeof(PermissionV2))!.GetSeedData().Where(s=>(int)s["Id"]!>=172 && (int)s["Id"]!<=174).ToList();
        check("No new report or export defaults",seeds.Count==3 && seeds.All(s=>Equals(s["DefaultEligible"],false)));
        var migrationSql=db.GetService<IMigrator>().GenerateScript("20261205064814_AddWorkCollaboration",migrationId);await File.WriteAllTextAsync("artifacts/workspace-phase8/migration.sql",migrationSql);
        check("Report SQL has no business writes or grants",!migrationSql.Contains("UPDATE ") && !migrationSql.Contains("DELETE ") && !migrationSql.Contains("DROP ") && !migrationSql.Contains("INSERT INTO [AuthV2RoleGrants]") && !migrationSql.Contains("INSERT INTO [DefaultPermissions]"));
        var actorState=new AccountStateV2("report-user",true,null,1,true,false,3,true,7,8);
        var permissions=PermissionCatalogV2.All.ToDictionary(p=>p.Code,p=>new PermissionStateV2(p.Code,p.Category,true,p.Id<149,p.Dependencies));
        var store=new MemoryStore{State=new(actorState,new(DataScopeV2.All,3,7,8,new HashSet<int>()),permissions,new HashSet<string>{"PersonalWorkTasks.View","PersonalWorkTasks.Report","PersonalWorkTasks.Export","WorkReports.View","WorkReports.Export"},new HashSet<string>(),new Dictionary<string,OverrideEffectV2>(),1)};
        var engine=new AuthorizationEngineV2(store);check("Personal report/export remain self path even with All scope",(await engine.CheckAsync("report-user","PersonalWorkTasks.Export")).Scope!.Kind==DataScopeV2.Self);
        store.State=store.State with{Overrides=new Dictionary<string,OverrideEffectV2>{{"PersonalWorkTasks.Report",OverrideEffectV2.Deny}}};check("Deny report dependency also denies export",!(await engine.CheckAsync("report-user","PersonalWorkTasks.Export")).Allowed);
        foreach(var mode in new[]{"personal","workspace","management"}){
            var resolution=await new EndpointResourceResolverV2(db).ResolveAsync(EndpointRegistryV2.Find("WorkReports","Export","GET")!,new Dictionary<string,object?>{{"filter",new WorkspaceReportFilter{Mode=mode,WorkspaceId=10}}},actorState);
            check("Resolver export requires correct view and export paths "+mode,resolution.Guard==true && resolution.Permissions.SequenceEqual(mode=="management"?new[]{"WorkReports.View","WorkReports.Export"}:new[]{"PersonalWorkTasks.Report","PersonalWorkTasks.Export"}));
        }
    }
    // Only substitutes SQL Server's DateDiff intrinsic when executing the actual projection with LINQ-to-objects.
    private sealed class LocalDateDiff:ExpressionVisitor
    {
        protected override Expression VisitMethodCall(MethodCallExpression node)=>node.Method.Name=="DateDiffMinute"?
            Expression.Call(typeof(WorkspaceReportChecks).GetMethod(nameof(Diff),System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic)!,Expression.Convert(Visit(node.Arguments[1]),typeof(DateTime?)),Expression.Convert(Visit(node.Arguments[2]),typeof(DateTime?))):base.VisitMethodCall(node);
    }
    private static int? Diff(DateTime? start,DateTime? end)=>start==null || end==null?null:(int)(end.Value.Ticks/TimeSpan.TicksPerMinute-start.Value.Ticks/TimeSpan.TicksPerMinute);
}
