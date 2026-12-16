using System.Security.Claims;
using System.Reflection;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Controllers;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.AuthorizationV2;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;
using NhatTanHRM.Services.AuthorizationV2;
using NhatTanHRM.Tests.Shared;

namespace NhatTanHRM.Tests.AuthorizationV2;

static class WorkCompletionValidationChecks
{
    public static async Task Run(Action<string,bool> check)
    {
        var options=new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase("work-completion-"+Guid.NewGuid())
            .ReplaceService<Microsoft.EntityFrameworkCore.Storage.IDbContextTransactionManager,MemoryTransactions>()
            .ConfigureWarnings(w=>w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning)).Options;
        var accessor=new HttpContextAccessor();
        await using var db=new ApplicationDbContext(options,accessor);
        db.AuthV2PolicyState.Add(new(){Slot=1,Version=1,ActorUserId="fixture"});
        for(var id=1;id<=3;id++){
            db.Employees.Add(new(){EmployeeID=id,EmployeeCode="RAM"+id,LastName="RAM",FirstName="Worker",isActive=true,BranchID=1});
            db.Users.Add(new(){Id="user"+id,UserName="user"+id,EmployeeID=id,isActive=true});
            db.Roles.Add(new IdentityRole{Id="role"+id,Name="Work role "+id,NormalizedName="WORK ROLE "+id});
            db.UserRoles.Add(new(){UserId="user"+id,RoleId="role"+id});
            db.AuthV2UserScopes.Add(new(){UserId="user"+id,Kind=DataScopeV2.Self,ActorUserId="fixture"});
        }
        foreach(var code in new[]{"PersonalWorkTasks.View","PersonalWorkTasks.SharedView","PersonalWorkTasks.Progress","PersonalWorkTasks.Review","PersonalWorkTasks.SubmitResult","PersonalWorkTasks.Create","PersonalWorkTasks.ManageReportForms"}){
            var p=PermissionCatalogV2.Find(code)!;
            db.AuthV2Permissions.Add(new(){Id=p.Id,Code=p.Code,CodeNormalized=p.Code.ToUpperInvariant(),ModuleCode="PersonalWorkTasks",ActionCode=p.Code.Split('.')[1],IsActive=true,DefaultEligible=false,Category=p.Category,ActionType=p.ActionType});
            for(var id=1;id<=3;id++)if(id!=2 || code!="PersonalWorkTasks.Progress")
                db.AuthV2RoleGrants.Add(new(){RoleId="role"+id,PermissionId=p.Id,ActorUserId="fixture"});
        }
        db.WorkWorkspaces.Add(new(){Id=1,Name="RAM workspace",OwnerEmployeeId=1,CreatedByEmployeeId=1,Members=[new(){EmployeeId=2,IsActive=true},new(){EmployeeId=3,IsActive=true}]});
        for(var id=1;id<=2;id++)db.WorkTasks.Add(new(){Id=id,Code="RAM-WORK-"+id,Title="Daily reconciliation",WorkspaceId=1,
            AssignedToEmployeeId=id,CreatedByEmployeeId=id,Status=WorkTaskStatus.InProgress,Privacy=WorkTaskPrivacy.Public,
            RowVersion=[1],WorkflowRulesJson=JsonSerializer.Serialize(new WorkTaskRules(Result:true))});
        db.WorkTasks.Add(new(){Id=3,Code="RAM-REVIEW",Title="Review task",WorkspaceId=1,AssignedToEmployeeId=2,CreatedByEmployeeId=1,ReviewerEmployeeId=1,RequiresReview=true,Status=WorkTaskStatus.PendingReview,Privacy=WorkTaskPrivacy.Public,RowVersion=[1],WorkflowRulesJson=JsonSerializer.Serialize(new WorkTaskRules(Review:true,Result:true))});
        await db.SaveChangesAsync();

        async Task<(IActionResult? Result,bool Executed)> Invoke(int user,int task,string version="AQ=="){
            var http=new DefaultHttpContext();http.Request.Method="POST";
            http.User=new(new ClaimsIdentity([new(ClaimTypes.NameIdentifier,"user"+user)],"Fixture"));
            accessor.HttpContext=http;
            await using var requestDb=new ApplicationDbContext(options,accessor);
            var descriptor=new ControllerActionDescriptor{ControllerName="MyWork",ActionName="ChangeStatus",
                ControllerTypeInfo=typeof(MyWorkController).GetTypeInfo(),MethodInfo=typeof(MyWorkController).GetMethod("ChangeStatus")!};
            var action=new ActionContext(http,new RouteData(),descriptor,new ModelStateDictionary());
            var controller=new MyWorkController(requestDb,null!,null!);
            var context=new ActionExecutingContext(action,[],new Dictionary<string,object?>{{"model",new WorkTaskStatusModel{Id=task,Status=WorkTaskStatus.Completed,RowVersion=version,Rating=5}}},controller);
            var executed=false;
            await new AuthorizationEnforcementFilterV2(requestDb).OnActionExecutionAsync(context,()=>{
                executed=true;return Task.FromResult(new ActionExecutedContext(action,[],controller){Result=new OkResult()});
            });
            return(context.Result,executed);
        }
        var optional=await Invoke(1,1);
        check("Non-review workspace task can complete without result even with legacy required snapshot",optional.Executed && optional.Result==null);
        var missing=await Invoke(1,3);
        check("Missing required result is HTTP 400 instead of AccessDenied",missing.Result is BadRequestObjectResult{StatusCode:400} && !missing.Executed);
        check("Completion error identifies missing result",missing.Result is BadRequestObjectResult{Value:string message} && message.Contains("kết quả thực hiện"));
        check("Validation cannot bypass missing Progress permission",(await Invoke(2,2)).Result is ForbidResult);
        check("Unrelated workspace member cannot finish another person's task",(await Invoke(3,1)).Result is ForbidResult);
        check("Stale completion version remains HTTP 409",(await Invoke(1,1,"stale")).Result is ConflictObjectResult);
        var task=await db.WorkTasks.SingleAsync(t=>t.Id==1);task.Result="Reconciliation result saved";await db.SaveChangesAsync();
        var ready=await Invoke(1,1);
        check("Authorized completion proceeds after saving required result",ready.Executed && ready.Result==null);
        var resultHttp=new DefaultHttpContext{User=new(new ClaimsIdentity([new(ClaimTypes.NameIdentifier,"user1")],"Fixture"))};
        accessor.HttpContext=resultHttp;
        var permissions=new PermissionService(db,accessor,null!,new AuthorizationEngineV2(new RequestAuthorizationStoreV2(db)));
        var resultController=new MyWorkController(db,permissions,null!){ControllerContext=new(){HttpContext=resultHttp}};
        check("Optional empty result can be saved through the actual action",await resultController.SubmitResult(1,null,"AQ==",default) is RedirectToActionResult && task.Result==null);
        db.WorkTaskChecklists.Add(new(){Id=1,WorkTaskId=1,Content="Remaining checklist",IsCompleted=false});await db.SaveChangesAsync();
        var checklist=await Invoke(1,1);
        check("Incomplete checklist returns clear business validation",checklist.Result is BadRequestObjectResult{Value:string text} && text.Contains("checklist") && !checklist.Executed);
        check("Permission remains enforced when checklist is incomplete",(await Invoke(3,1)).Result is ForbidResult);
        check("Validation checks never complete stored tasks",await db.WorkTasks.Where(t=>t.Id!=3).AllAsync(t=>t.Status==WorkTaskStatus.InProgress) && (await db.WorkTasks.SingleAsync(t=>t.Id==3)).Status==WorkTaskStatus.PendingReview);
        await Regeneration(db,permissions,check);
    }

    private static async Task Regeneration(ApplicationDbContext db,PermissionService permissions,Action<string,bool> check)
    {
        var zone=WorkRecurrencePolicy.Zone("Asia/Ho_Chi_Minh");
        var today=TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow,zone).Date;
        var period=TimeZoneInfo.ConvertTimeToUtc(today,zone);
        var next=period.AddDays(1);
        var blueprint=new WorkTaskBlueprint{Standalone=true,RecurringDeadlineTime=new(23,0),Nodes=[new(){Key=1,SourceTaskId=1,Title="Regenerated daily task",AssigneeId=1,Privacy=WorkTaskPrivacy.Private,OriginalAudience=[1],Weight=1,StartOffsetMinutes=0,DueOffsetMinutes=1380,Rules=new(Result:false)}]};
        var schedule=new WorkRecurringSchedule{Id=90,Name="RAM daily schedule",OwnerUserId="user1",OwnerEmployeeId=1,CreationKey=Guid.NewGuid(),BlueprintJson=WorkTaskBlueprintPolicy.Serialize(blueprint),StartsAtLocal=today,Frequency=WorkRepeatFrequency.Daily,NextIndex=1,NextRunAtUtc=next,RowVersion=[1],IsPaused=false};
        db.WorkRecurringSchedules.Add(schedule);
        var old=new WorkTask{Id=900,Code="RAM-REMOVED",Title="Removed daily task",CreatedByEmployeeId=1,AssignedToEmployeeId=1,Visibility=WorkTaskVisibility.Private,IsArchived=true,Status=WorkTaskStatus.InProgress,RecurringScheduleId=90,RecurringPeriodUtc=period};
        db.WorkTasks.Add(old);
        var occurrence=new WorkRecurringOccurrence{ScheduleId=90,ScheduledAtUtc=period,RootTaskId=900,Status=WorkOccurrenceStatus.Created,ProcessedAtUtc=period};
        db.WorkRecurringOccurrences.Add(occurrence);await db.SaveChangesAsync();
        var service=new WorkTaskRepeatingService(db,permissions,"user1",1);
        var draft=await service.Draft(new(){Name="Clock draft",AssigneeEmployeeId=1,StartDate=DateOnly.FromDateTime(today),StartTime=new(9,0),DeadlineUnit="clock",DeadlineTime=new(23,0),Privacy=WorkTaskPrivacy.Private,EndMode="count",MaxOccurrences=2},default);
        var savedDefinition=WorkTaskBlueprintPolicy.Read(draft.Candidate.BlueprintJson!);
        check("Clock input is converted by the actual draft command",draft.Candidate.DeadlineOffsetMinutes==840 && draft.Blueprint.Nodes.Single().DueOffsetMinutes==840);
        check("Clock mode survives persisted blueprint serialization",savedDefinition.RecurringDeadlineTime==new TimeOnly(23,0));
        var childFields=new List<WorkReportField>{new(){Key="childSales",Name="Child sales",Type=WorkReportFieldType.Money}};
        var detailed=await service.Draft(new(){Name="Parent report",AssigneeEmployeeId=1,StartDate=DateOnly.FromDateTime(today),StartTime=new(9,0),Privacy=WorkTaskPrivacy.Private,EndMode="count",MaxOccurrences=2,IncludeChildren=true,EditReportForm=true,ApplyReportFormToChildren=true,
            Fields=[new(){Key="parentSales",Name="Parent sales",Type=WorkReportFieldType.Money}],NodesJson=JsonSerializer.Serialize(new WorkBlueprintNode[]{new(){Key=1},new(){Key=2,ParentKey=1,Title="Custom child",AssigneeId=1,Weight=2,Privacy=WorkTaskPrivacy.Private,HasOwnReportForm=true,ReportSchemaJson=JsonSerializer.Serialize(childFields),Checklists=["Close till"],Rules=new(Acceptance:true,Notifications:false)},new(){Key=3,ParentKey=1,Title="Shared child",AssigneeId=1,Weight=1}})},default);
        var detailedSaved=WorkTaskBlueprintPolicy.Read(detailed.Candidate.BlueprintJson!);
        var child=detailedSaved.Nodes.Single(n=>n.Key==2);var shared=detailedSaved.Nodes.Single(n=>n.Key==3);
        check("Recurring child keeps its own report when parent applies a common form",child.HasOwnReportForm && WorkTaskReportService.Read(child.ReportSchemaJson!).Single().Key=="childSales");
        check("Other recurring children still inherit the common report",WorkTaskReportService.Read(shared.ReportSchemaJson!).Single().Key=="parentSales");
        check("Recurring child execution settings and checklist survive serialization",child.Checklists.SequenceEqual(new[]{"Close till"}) && child.Rules.Acceptance && child.Rules.Notifications==false && child.Weight==2);
        await service.State(90,"regenerate","AQ==",default);
        var first=occurrence.RootTaskId!.Value;
        var regenerated=await db.WorkTasks.SingleAsync(t=>t.Id==first);
        check("Regeneration creates a new work ID and preserves removed work",first!=900 && old.IsArchived && await db.WorkTasks.AnyAsync(t=>t.Id==900));
        check("Regenerated clock deadline is 23:00 on the original local day",regenerated.StartAt==today && regenerated.DueAt==today.AddHours(23));
        check("Regeneration preserves the next scheduled period",schedule.NextIndex==1 && schedule.NextRunAtUtc==next);
        check("Only one occurrence record is retained for the period",await db.WorkRecurringOccurrences.CountAsync(o=>o.ScheduleId==90)==1);
        check("Regeneration audit retains old and new root references",await db.WorkTaskRepeatAudits.AnyAsync(a=>a.ScheduleId==90 && a.Action=="OccurrenceRegenerated" && a.BeforeJson!.Contains("900") && a.AfterJson!.Contains(first.ToString())));
        var count=await db.WorkTasks.CountAsync();var blocked=false;
        try{await service.State(90,"regenerate","AQ==",default);}catch(RequestRuleException){blocked=true;}
        check("A second regeneration cannot duplicate existing work",blocked && await db.WorkTasks.CountAsync()==count);
        regenerated.Status=WorkTaskStatus.Cancelled;await db.SaveChangesAsync();
        await service.State(90,"regenerate","AQ==",default);
        check("Cancelled generated work can be regenerated again with a fresh ID",occurrence.RootTaskId!=first && await db.WorkTasks.CountAsync()==count+1);
        var current=await db.WorkTasks.SingleAsync(t=>t.Id==occurrence.RootTaskId);current.Status=WorkTaskStatus.Cancelled;
        db.WorkTasks.Add(new(){Code="RAM-CHILD",Title="Active old child",ParentTaskId=current.Id,CreatedByEmployeeId=1,AssignedToEmployeeId=1,Visibility=WorkTaskVisibility.Private,Status=WorkTaskStatus.InProgress});await db.SaveChangesAsync();
        count=await db.WorkTasks.CountAsync();blocked=false;
        try{await service.State(90,"regenerate","AQ==",default);}catch(RequestRuleException){blocked=true;}
        check("Active old child blocks regeneration of the tree",blocked && await db.WorkTasks.CountAsync()==count);
        var denied=false;try{await new WorkTaskRepeatingService(db,permissions,"user2",2).State(90,"regenerate","AQ==",default);}catch(UnauthorizedAccessException){denied=true;}
        check("Only the schedule owner can regenerate its work",denied);
    }
}
