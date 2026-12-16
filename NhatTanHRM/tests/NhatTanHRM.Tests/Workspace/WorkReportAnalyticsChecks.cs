using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;
using ClosedXML.Excel;

namespace NhatTanHRM.Tests.Workspace;

internal static class WorkReportAnalyticsChecks
{
    public static void Run(ApplicationDbContext db,Action<string,bool> check)
    {
        var utc=new DateTime(2026,12,7,1,0,0,DateTimeKind.Utc);
        var f=WorkspaceReportQuery.Normalize(new(),utc);
        var allowed=WorkspaceReportQuery.Authorized(db,3,true,false);
        var service=new WorkReportAnalysisService(db);
        var q=service.Query(allowed,f);
        foreach(var dimension in new[]{"branch","department","employee","workspace","group","status","priority","time"}){
            var sql=WorkspaceReportQuery.Groups(q,dimension).ToQueryString();
            check("New report dimension preserves SQL ACL and leaf aggregation "+dimension,sql.Contains("GROUP BY") && sql.Contains("Privacy") && sql.Contains("WorkWorkspaceMembers"));
        }
        var advanced=service.Query(allowed,f with{BranchId=1,DepartmentId=2,CreatorId=3,LabelId=4,RatingFrom=2,RatingTo=4,ReviewState="accepted",Tree="leaves",ResultState="with"}).ToQueryString();
        check("Advanced report filtering translates without materializing tasks",advanced.Contains("WorkTaskReviews") && advanced.Contains("WorkTaskLabels") && advanced.Contains("EXISTS") && advanced.Contains("BranchId"));
        var reviews=new[]{
            new WorkTaskReview{WorkTaskId=1,ReviewedAtUtc=utc,Accepted=false,Rating=5},new(){WorkTaskId=1,ReviewedAtUtc=utc,Accepted=true,Rating=4},new(){WorkTaskId=1},
            new(){WorkTaskId=2,ReviewedAtUtc=utc,Accepted=true},new(){WorkTaskId=2,ReviewedAtUtc=utc,Accepted=true,Rating=6},
            new(){WorkTaskId=3,Accepted=true,Rating=5},new(){WorkTaskId=4,ReviewedAtUtc=utc,Accepted=true,Rating=0}
        }.AsQueryable();
        var summary=WorkspaceReportQuery.ReviewSummary(reviews).Single();
        check("Review rounds stay distinct from unique task counts",summary.Submitted==7 && summary.UniqueSubmitted==4 && summary.UniqueAccepted==3 && summary.UniqueReworked==1);
        check("Review acceptance excludes pending rounds from denominator",summary.Accepted==4 && summary.Reworked==1 && summary.Pending==2 && summary.AcceptanceRate==80);
        check("Only accepted decided valid scores contribute to quality",summary.Rated==1 && summary.AverageRating==4);
        check("Average rounds uses distinct submitted tasks",summary.AverageRounds==1.75m);
        check("Incomplete legacy history never invents first-attempt acceptance",summary.FirstAcceptanceRate==null && summary.FirstDecisionSamples==0);
        var ungraded=WorkspaceReportQuery.ReviewSummary(new[]{new WorkTaskReview{WorkTaskId=1}}.AsQueryable()).Single();
        check("Ungraded and undecided reviews have no zero score or acceptance rate",ungraded.Rated==0 && ungraded.AverageRating==null && ungraded.AcceptanceRate==null);
        var parent=new WorkTask{Id=1,AssignedToEmployeeId=1,AssignedToEmployee=new(){EmployeeCode="A"},Status=WorkTaskStatus.InProgress,CreatedAtUtc=utc};
        var child=new WorkTask{Id=2,ParentTaskId=1,AssignedToEmployeeId=2,AssignedToEmployee=new(){EmployeeCode="B"},CreatedAtUtc=utc};parent.Children=[child];
        var facts=service.Query(new[]{parent,child}.AsQueryable(),f with{EmployeeId=1});
        check("Post-source employee filter cannot turn an authorized parent into a leaf",facts.Single().Id==1 && !facts.Single().Leaf);
        foreach(var tree in new[]{"roots","children","leaves"})check("Report hierarchy subset "+tree,service.Query(new[]{parent,child}.AsQueryable(),f with{Tree=tree}).Count()==1);
        var report=new WorkReportLayout();report.Widgets=report.Widgets.Select(w=>w.Id=="status"?w with{Enabled=false}:w).ToArray();
        var management=new WorkAnalyticsLayout{Tab="all"};
        var combined=WorkDashboardPreferences.Merge(JsonSerializer.Serialize(management),JsonSerializer.Serialize(report),true);
        check("Saving reports preserves existing Management layout",WorkAnalyticsLayout.Read(combined).Tab=="all" && !WorkDashboardPreferences.Report(combined).Shows("status"));
        management.Tab="groups";combined=WorkDashboardPreferences.Merge(combined,JsonSerializer.Serialize(management),false);
        check("Saving Management preserves independent report configuration",WorkAnalyticsLayout.Read(combined).Tab=="groups" && !WorkDashboardPreferences.Report(combined).Shows("status"));
        check("Legacy and malformed preference values fall back safely",WorkDashboardPreferences.Report(null).Tab=="overview" && WorkDashboardPreferences.Report("[]").Tab=="overview");
        var invalid=false;try{WorkReportLayout.Parse(JsonSerializer.Serialize(new WorkReportLayout{Columns=[new("name",49,true)]}));}catch(RequestRuleException){invalid=true;}
        check("Report preference validation rejects invalid columns",invalid);
        var zero=new WorkReportComparison("x","x",10,0);var rate=new WorkReportComparison("r","r",75,50,true);
        check("Zero prior period never yields infinity",zero.Change==null && zero.Difference==10);
        check("Rate comparison uses percentage point differences",rate.Difference==25);
        var buckets=WorkAnalyticsCalendar.Buckets(new(2026,12,1),new(2026,12,31),"week");
        check("Shared time buckets clip endpoints and never overlap",buckets.First().From==new DateOnly(2026,12,1) && buckets.Last().To==new DateOnly(2026,12,31) && buckets.Zip(buckets.Skip(1)).All(p=>p.First.To.AddDays(1)==p.Second.From));
        check("Comparison presets align displayed current cohort",WorkspaceReportQuery.Normalize(new(){Compare="month"},utc).From==new DateTime(2026,12,1));
        var link=WorkReportLinks.Link(f with{BranchId=1,DepartmentId=2},new{tab="details",metric="accepted",drillDimension="employee",drillId=3});
        check("Report drilldown retains common organization filters",link.Contains("branchId=1") && link.Contains("departmentId=2") && link.Contains("drillId=3"));
        var selected=service.Selected(q,f with{Metric="accepted",DrillDimension="branch",DrillId=1}).ToQueryString();
        check("Review drilldown remains task-rooted and privacy filtered",selected.Contains("WorkTaskReviews") && selected.Contains("EXISTS") && selected.Contains("Privacy"));
        var bytes=WorkspaceReportExcel.Create(new WorkspaceReportPage{Filter=f with{Sheets=["overview","reviews"]},Reviews=summary});
        using var book=new XLWorkbook(new MemoryStream(bytes));
        check("New Excel exports only selected sheets",book.Worksheets.Count==2 && book.Worksheets.Contains("Tổng quan") && book.Worksheets.Contains("Nghiệm thu"));
        check("New Excel carries filter/formula metadata without formulas",book.Worksheets.All(ws=>ws.CellsUsed().All(c=>!c.HasFormula && !c.HasHyperlink)) && book.Worksheet(1).CellsUsed().Any(c=>c.GetString().Contains("Bộ lọc:")));
        var unsafeBook=WorkspaceReportExcel.Create(new WorkspaceReportPage{Filter=f with{Sheets=["tasks"]},Tasks=[new(){Code="=1+1",Title="@SUM(A1)",EmployeeName="+1"}]});
        using var textBook=new XLWorkbook(new MemoryStream(unsafeBook));check("New task export keeps business text literal",textBook.Worksheet(1).Cell(2,1).GetString()=="=1+1" && !textBook.Worksheet(1).Cell(2,1).HasFormula);
        check("Report UI defaults to overview without modifying stored business data",new WorkReportLayout().Tab=="overview" && WorkReportLayout.ForTab("details").Length==0);
        check("Report review SQL retains valid rating and distinct counts",WorkspaceReportQuery.Reviews(db,q).ToQueryString().Contains("DISTINCT"));
        var listBytes=WorkTaskListExcel.Create([new(){Code="=1+1",Title="@SUM(A1)",CreatorName="Sender",Status=WorkTaskStatus.InProgress,Priority=WorkTaskPriority.High,WorkspaceId=10,CustomStatusId=7,Progress=25}],"Current source","tab=assigned&resolved=true",[new(){Id=7,WorkspaceId=10,Status=WorkTaskStatus.InProgress,Name="Custom status"}],[new(){WorkspaceId=10,Priority=WorkTaskPriority.High,Name="Custom priority"}]);
        using var listBook=new XLWorkbook(new MemoryStream(listBytes));
        check("MyWork Excel preserves custom status/priority and current values",listBook.Worksheet(1).Cell(2,7).GetString()=="Custom status" && listBook.Worksheet(1).Cell(2,8).GetString()=="Custom priority" && listBook.Worksheet(1).Cell(2,9).GetValue<decimal>()==25);
        check("MyWork Excel keeps text literal and includes applied filters",listBook.Worksheet(1).Cell(2,1).GetString()=="=1+1" && !listBook.Worksheet(1).Cell(2,1).HasFormula && listBook.Worksheet(2).Cell(2,2).GetString().Contains("resolved=true"));
        check("MyWork export endpoint is explicitly mapped",NhatTanHRM.Services.AuthorizationV2.Endpoints.EndpointRegistryV2.Find("MyWork","Export","GET")!=null);
        var reportFields=new WorkReportField[]{new(){Key="note",Name="Ghi chú",Order=1},new(){Key="number",Name="Số lượng",Type=WorkReportFieldType.Number,Order=2},new(){Key="total",Name="Tổng hợp",Type=WorkReportFieldType.Number,InputSource=WorkReportInputSource.Aggregate,Aggregate=WorkReportAggregate.Sum,SourceCode="number",Order=3}};
        var submission=new WorkTaskReportSubmission{WorkTaskId=42,SchemaVersion=3,SchemaJson=System.Text.Json.JsonSerializer.Serialize(reportFields),ValuesJson="{\"note\":\"=SUM(A1)\",\"number\":\"12.5\",\"total\":\"999\"}",SubmittedAtUtc=new(2026,12,16,17,0,0)};
        var reportBytes=WorkTaskListExcel.Create([new(){Id=42,Code="T42",Title="Công việc"},new(){Id=43,Code="T43"}],"personal","",reports:new Dictionary<int,WorkTaskListExcel.Report>{{42,new(submission,"Người nộp",new Dictionary<string,string?>{{"total","5"}})}});
        using var reportBook=new XLWorkbook(new MemoryStream(reportBytes));var reportSheet=reportBook.Worksheet("Báo cáo công việc");
        check("Task export includes submitted schema fields, author and Vietnam timestamp",reportSheet.Cell(2,3).GetValue<int>()==3 && reportSheet.Cell(2,4).GetString()=="Ghi chú" && reportSheet.Cell(2,7).GetString()=="Người nộp" && reportSheet.Cell(2,8).GetString()=="2026-12-17 00:00");
        check("Task report export keeps text literal and numeric values usable",reportSheet.Cell(2,6).GetString()=="=SUM(A1)" && !reportSheet.Cell(2,6).HasFormula && reportSheet.Cell(3,6).GetValue<decimal>()==12.5m);
        check("Task report export uses authorized calculation instead of stored aggregate",reportSheet.Cell(4,6).GetValue<decimal>()==5m);
        check("Task report export identifies work without submitted reports",reportSheet.Cell(5,1).GetString()=="T43" && reportSheet.Cell(5,6).GetString()=="Chưa nộp báo cáo");
        var resolver=new NhatTanHRM.Services.AuthorizationV2.Endpoints.EndpointResourceResolverV2(db);
        var actor=new NhatTanHRM.Services.AuthorizationV2.AccountStateV2("test",true,null,1,true,false,3,true,1,1);
        var exportRule=resolver.ResolveAsync(NhatTanHRM.Services.AuthorizationV2.Endpoints.EndpointRegistryV2.Find("MyWork","Export","GET")!,new Dictionary<string,object?>(),actor).GetAwaiter().GetResult();
        check("MyWork export requires its existing separate export permission",exportRule.Permissions.Contains("PersonalWorkTasks.Export") && exportRule.Permissions.Contains("PersonalWorkTasks.View"));
        var noEmployee=resolver.ResolveAsync(NhatTanHRM.Services.AuthorizationV2.Endpoints.EndpointRegistryV2.Find("MyWork","Export","GET")!,new Dictionary<string,object?>(),actor with{EmployeeId=null,EmployeeActive=false,VerifiedSuperAdmin=true}).GetAwaiter().GetResult();
        check("Unlinked administrator cannot export a personal task list",noEmployee.Guard==false && noEmployee.Reason=="ActiveEmployeeRequired");
    }
}
