using System.Reflection;
using System.Security.Claims;
using System.Text.Json;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Controllers;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.AuthorizationV2;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;
using NhatTanHRM.Services.AuthorizationV2;

namespace NhatTanHRM.Tests.Workspace;

internal static class ManagementReportPrivacyChecks
{
    public static async Task Run(Action<string,bool> check)
    {
        var accessor=new HttpContextAccessor();
        await using var db=new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase("report-privacy-"+Guid.NewGuid()).ConfigureWarnings(w=>w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning)).Options,accessor);
        db.AuthV2PolicyState.Add(new(){Slot=1,Version=1,ActorUserId="fixture"});
        for(var id=1;id<=5;id++){
            if(id<5)db.Employees.Add(new(){EmployeeID=id,EmployeeCode="R"+id,LastName="Report",FirstName="User "+id,isActive=true,BranchID=id==4?2:1});
            db.Users.Add(new(){Id="report"+id,UserName="report"+id,EmployeeID=id==5?null:id,isActive=true});
            db.Roles.Add(new IdentityRole{Id="report-role"+id,Name="Report role "+id,NormalizedName="REPORT ROLE "+id});
            db.UserRoles.Add(new(){UserId="report"+id,RoleId="report-role"+id});
            db.AuthV2UserScopes.Add(new(){UserId="report"+id,Kind=id==3?DataScopeV2.OwnBranch:DataScopeV2.All,ActorUserId="fixture"});
        }
        db.Employees.Add(new(){EmployeeID=9,EmployeeCode="LIEN",LastName="Nguyễn Thị",FirstName="Liên",isActive=true,BranchID=1});
        foreach(var code in new[]{"WorkReports.View","WorkReports.Export","PersonalWorkTasks.View"}){
            var p=PermissionCatalogV2.Find(code)!;
            db.AuthV2Permissions.Add(new(){Id=p.Id,Code=p.Code,CodeNormalized=p.Code.ToUpperInvariant(),ModuleCode=p.Code.Split('.')[0],ActionCode=p.Code.Split('.')[1],IsActive=true,DefaultEligible=false,Category=p.Category,ActionType=p.ActionType});
            for(var id=1;id<=5;id++)if(code=="WorkReports.View" && id!=4 || code=="WorkReports.Export" && id is 2 or 3 || code=="PersonalWorkTasks.View" && id==4)
                db.AuthV2RoleGrants.Add(new(){RoleId="report-role"+id,PermissionId=p.Id,ActorUserId="fixture"});
        }
        db.WorkWorkspaces.Add(new(){Id=10,Name="Private workspace",OwnerEmployeeId=9,CreatedByEmployeeId=9});
        for(var id=1;id<=6;id++)db.WorkTasks.Add(new(){Id=id,Code="REPORT-"+id,Title="Private task "+id,WorkspaceId=id is 2 or 3 or 4?10:null,
            Privacy=id==2?WorkTaskPrivacy.Private:id==3?WorkTaskPrivacy.Restricted:id==4?WorkTaskPrivacy.Public:null,Visibility=id==4?WorkTaskVisibility.Shared:WorkTaskVisibility.Private,
            CreatedByEmployeeId=id is 4 or 6?4:9,AssignedToEmployeeId=id is 4 or 6?4:9,BranchId=id is 4 or 6?2:1,ParentTaskId=id==6?1:null,
            Status=WorkTaskStatus.InProgress,IsArchived=id==5,CreatedAtUtc=DateTime.UtcNow.AddHours(-1),RowVersion=[1],Weight=1});
        var parentFields=new List<WorkReportField>{new(){Key="total",Name="Total",Type=WorkReportFieldType.Number,InputSource=WorkReportInputSource.Aggregate,Aggregate=WorkReportAggregate.Sum,SourceCode="value",SourceTaskIds=[6],RequireAllSources=true}};
        var leafFields=new List<WorkReportField>{new(){Key="value",Name="Value",Type=WorkReportFieldType.Number}};
        db.WorkTaskReportSchemas.AddRange(new(){WorkTaskId=1,SchemaJson=JsonSerializer.Serialize(parentFields),CreatedByEmployeeId=9},new(){WorkTaskId=6,SchemaJson=JsonSerializer.Serialize(leafFields),CreatedByEmployeeId=4});
        db.WorkTaskReportSubmissions.Add(new(){Id=1,WorkTaskId=6,SchemaVersion=1,SchemaJson=JsonSerializer.Serialize(leafFields),ValuesJson="{\"value\":\"42\"}",SubmittedByEmployeeId=4});
        await db.SaveChangesAsync();db.ChangeTracker.Clear();

        WorkReportsController Controller(int user,string action="Index"){
            var http=new DefaultHttpContext();http.Request.Method="GET";http.User=new(new ClaimsIdentity([new(ClaimTypes.NameIdentifier,"report"+user)],"Fixture"));accessor.HttpContext=http;
            http.Request.RouteValues["controller"]="WorkReports";http.Request.RouteValues["action"]=action;
            var descriptor=new ControllerActionDescriptor{ControllerName="WorkReports",ActionName=action,ControllerTypeInfo=typeof(WorkReportsController).GetTypeInfo(),MethodInfo=typeof(WorkReportsController).GetMethod(action)!};
            return new(db,new PermissionService(db,accessor,null!),null!){ControllerContext=new ControllerContext(new ActionContext(http,new RouteData(),descriptor)),ViewData=new(new EmptyModelMetadataProvider(),new ModelStateDictionary()),TempData=new TempDataDictionary(http,new EmptyTempData())};
        }
        var filter=new WorkspaceReportFilter{Mode="management",Tab="details",DatePreset="all"};
        foreach(var user in new[]{1,2,5}){
            var controller=Controller(user);var result=await controller.Index(filter);
            check("Report permission includes all private tasks without personal-view or SuperAdmin: "+user,result is ViewResult{Model:WorkspaceReportPage p} && p.TaskCount==5 && p.Tasks.Select(t=>t.Id).SequenceEqual(new[]{1,2,3,4,6}));
            check("Export permission remains separate from view: "+user,result is ViewResult{Model:WorkspaceReportPage p2} && p2.CanExport==(user==2));
        }
        var branch=await Controller(3).Index(filter);
        check("Report data scope still excludes other branches",branch is ViewResult{Model:WorkspaceReportPage bp} && bp.TaskCount==3 && bp.Tasks.Select(t=>t.Id).SequenceEqual(new[]{1,2,3}));
        check("Personal-view permission alone cannot view management reports",await Controller(4).Index(filter) is ForbidResult);
        check("Management report permission does not grant personal report mode",await Controller(1).Index(filter with{Mode="personal"}) is ForbidResult);
        check("View-only user cannot export private work",await Controller(1,"Export").Export(filter) is ForbidResult);
        var export=await Controller(2,"Export").Export(filter with{Sheets=["tasks"]});
        check("Export includes the same five authorized task records",export is FileContentResult);
        if(export is FileContentResult file){using var workbook=new XLWorkbook(new MemoryStream(file.FileContents));check("Excel includes personal and workspace-private titles",workbook.Worksheets.Any(ws=>ws.CellsUsed().Any(c=>c.GetString()=="Private task 1")) && workbook.Worksheets.Any(ws=>ws.CellsUsed().Any(c=>c.GetString()=="Private task 2")));}
        var detailsController=Controller(1,"Details");var details=await detailsController.Details(2,filter,default);
        check("Report-only viewer can open workspace-private details read-only",details is PartialViewResult{Model:WorkTask t} && t.Id==2 && detailsController.ViewData["ReportReadOnly"] is true && detailsController.ViewData["CanAct"] is not true && detailsController.ViewData["CanEditTask"] is not true);
        check("Report drilldown cannot cross its branch scope",await Controller(3,"Details").Details(4,filter,default) is NotFoundResult);
        check("Archived work remains excluded from report drilldown",await Controller(2,"Details").Details(5,filter,default) is NotFoundResult);
        var aggregateController=Controller(1,"Details");await aggregateController.Details(1,filter,default);
        check("Report viewer can read aggregates from authorized private child work",aggregateController.ViewData["WorkReport"] is WorkReportDetail aggregate && aggregate.Values.GetValueOrDefault("total")=="42");
        var branchController=Controller(3,"Details");await branchController.Details(1,filter,default);
        check("Private aggregates never use child work outside the report data scope",branchController.ViewData["WorkReport"] is WorkReportDetail limited && limited.Values.GetValueOrDefault("total")==null);
        var httpController=Controller(5);var action=httpController.ControllerContext;
        var context=new ActionExecutingContext(action,[],new Dictionary<string,object?>{{"filter",filter}},httpController);var executed=false;
        await new AuthorizationEnforcementFilterV2(db).OnActionExecutionAsync(context,()=>{executed=true;return Task.FromResult(new ActionExecutedContext(action,[],httpController){Result=new OkResult()});});
        check("Unlinked report-only account passes the real management endpoint guard",executed && context.Result==null);
        executed=false;context=new(action,[],new Dictionary<string,object?>{{"filter",filter}},httpController);
        await new WorkWorkspaceMutationFilter(db).OnActionExecutionAsync(context,()=>{executed=true;return Task.FromResult(new ActionExecutedContext(action,[],httpController){Result=new OkResult()});});
        check("Report reads do not require an invented employee identity",executed && context.Result==null);
        foreach(var user in new[]{1,3,5}){
            var subject=await Controller(user,"Subject").Subject(filter with{DrillDimension="employee",DrillId=9});
            check("Employee modal includes authorized private work for report-only viewer: "+user,subject is PartialViewResult{Model:WorkReportSubject p} && p.Total==3 && p.Tasks.All(t=>t.AssignedToEmployeeId==9));
        }
        foreach(var view in new[]{"list","board","calendar"}){
            var subject=await Controller(1,"Subject").Subject(filter with{DrillDimension="workspace",DrillId=10},view);
            check("Workspace observation uses the same report source in "+view,subject is PartialViewResult{Model:WorkReportSubject p} && p.Total==3 && p.View==view && p.Tasks.All(t=>t.WorkspaceId==10));
        }
        var personal=await Controller(1,"Subject").Subject(filter with{DrillDimension="workspace",DrillId=0});
        check("Personal-space modal keeps authorized cross-space parent/child rows",personal is PartialViewResult{Model:WorkReportSubject ps} && ps.Total==2 && ps.Children.ContainsKey(1));
        var empty=await Controller(1,"Subject").Subject(filter with{DrillDimension="employee",DrillId=9,Status=WorkTaskStatus.Completed});
        check("Changing modal status to an empty set keeps the authorized heading",empty is PartialViewResult{Model:WorkReportSubject ep} && ep.Total==0 && ep.Name.Contains("Liên"));
        check("Employee modal cannot cross branch scope",await Controller(3,"Subject").Subject(filter with{DrillDimension="employee",DrillId=4}) is NotFoundResult);
        check("Modal requires report permission",await Controller(4,"Subject").Subject(filter with{DrillDimension="employee",DrillId=9}) is ForbidResult);
        check("Modal rejects invalid views",await Controller(1,"Subject").Subject(filter with{DrillDimension="employee",DrillId=9},"edit") is BadRequestObjectResult);
        check("Modal requires an explicit supported subject",await Controller(1,"Subject").Subject(filter) is BadRequestObjectResult);
        foreach(var tab in new[]{"employees","workspaces","groups"}){
            var grouped=await Controller(1).Index(filter with{Tab=tab});
            check("Unified report exposes grouped tab "+tab,grouped is ViewResult{Model:WorkspaceReportPage p} && p.GroupCount>0 && p.Filter.Dimension==(tab=="employees"?"employee":tab=="workspaces"?"workspace":"group"));
        }
        var subjectController=Controller(5,"Subject");action=subjectController.ControllerContext;
        context=new(action,[],new Dictionary<string,object?>{{"filter",filter with{DrillDimension="employee",DrillId=9}}},subjectController);executed=false;
        await new AuthorizationEnforcementFilterV2(db).OnActionExecutionAsync(context,()=>{executed=true;return Task.FromResult(new ActionExecutedContext(action,[],subjectController){Result=new OkResult()});});
        check("Unlinked account passes the registered modal endpoint guard",executed && context.Result==null);
        executed=false;
        await new WorkWorkspaceMutationFilter(db).OnActionExecutionAsync(context,()=>{executed=true;return Task.FromResult(new ActionExecutedContext(action,[],subjectController){Result=new OkResult()});});
        check("Modal read does not require a linked employee",executed && context.Result==null);
        check("Sidebar exposes one unified report page",!SidebarServiceV2.Entries.Any(e=>e.Key=="work-management") && SidebarServiceV2.Entries.Count(e=>e.Key=="work-reports")==1);
        var groupingSubject=await Controller(1,"Subject").Subject(filter with{DrillDimension="workspace",DrillId=0},groupBy:"priority");
        check("Modal grouping travels with the authorized subject",groupingSubject is PartialViewResult{Model:WorkReportSubject gp} && gp.GroupBy=="priority" && gp.Total==2);
        check("Unknown modal grouping is rejected",await Controller(1,"Subject").Subject(filter with{DrillDimension="employee",DrillId=9},groupBy:"invalid") is BadRequestObjectResult);
        if(groupingSubject is PartialViewResult{Model:WorkReportSubject sample}){
            var items=sample.Tasks.Select(t=>t.Id==6?t with{Priority=WorkTaskPriority.High,Status=WorkTaskStatus.Completed}:t).ToArray();
            foreach(var mode in WorkReportSubjectGrouping.Options.Keys){
                var groups=WorkReportSubjectGrouping.Build(items,mode,DateTime.UtcNow.AddHours(7));
                var displayed=groups.SelectMany(g=>g.Tasks.Concat(g.Children.Values.SelectMany(c=>c))).Select(t=>t.Id).Order().ToArray();
                check("Report grouping keeps every parent and child exactly once: "+mode,displayed.SequenceEqual(items.Select(t=>t.Id).Order()) && groups.Sum(g=>g.TaskCount)==items.Length);
                if(mode=="priority")check("Cross-group child retains authorized parent context",groups.Any(g=>g.AncestorPaths.TryGetValue(6,out var names) && names.Contains(items.Single(t=>t.Id==1).Title)));
            }
        }
        check("Reading reports never changes task data",!db.ChangeTracker.HasChanges() && await db.WorkTasks.CountAsync()==6);
    }
    private sealed class EmptyTempData:ITempDataProvider
    {
        public IDictionary<string,object> LoadTempData(HttpContext context)=>new Dictionary<string,object>();
        public void SaveTempData(HttpContext context,IDictionary<string,object> values){}
    }
}
