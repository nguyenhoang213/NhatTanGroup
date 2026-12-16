using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Services;
using NhatTanHRM.Services.AuthorizationV2.Endpoints;

namespace NhatTanHRM.Tests.Workspace;

static class SystemWorkChecks
{
    public static void Run(ApplicationDbContext db, Action<string,bool> check)
    {
        var task = new WorkTask { WorkspaceId=1,Workspace=new(){Id=1,OwnerEmployeeId=4},AssignedToEmployeeId=2,
            CreatedByEmployeeId=null,CreatedByUserId="admin-a",Privacy=WorkTaskPrivacy.Private };
        check("System assignment has no invented employee in its audience",WorkTaskEditingPolicy.Related(task).SequenceEqual([2]));
        check("System assignment issuer can open its private task",SystemWorkAccess.ReadPredicate("admin-a").Compile()(task));
        check("Another administrator cannot inspect private assignments",!SystemWorkAccess.ReadPredicate("admin-b").Compile()(task));
        task.CreatedByUserId=null;
        check("An administrator cannot inspect old private tasks",!SystemWorkAccess.ReadPredicate("admin-a").Compile()(task));
        task.Privacy=WorkTaskPrivacy.Public;
        check("Public project work is readable without invented membership",SystemWorkAccess.ReadPredicate("admin-a").Compile()(task));
        task.WorkspaceId=null;task.Workspace=null;
        check("System assignment page excludes all personal work",!SystemWorkAccess.ReadPredicate("admin-a").Compile()(task));
        task.WorkspaceId=1;task.Workspace=new(){Id=1,OwnerEmployeeId=4};task.Privacy=WorkTaskPrivacy.Restricted;
        check("System creator is excluded from employee relationship predicates",!WorkWorkspaceAccess.RelationPredicate(4,"created").Compile()(task));
        check("Workspace owner can process system task extension with normal permissions",WorkTaskWorkflowPolicy.CanDecide(task,task.Workspace,4,2,WorkOperationalKind.Extension));
        check("Assignee cannot approve own extension for system task",!WorkTaskWorkflowPolicy.CanDecide(task,task.Workspace,2,2,WorkOperationalKind.Extension));
        check("Unrelated member cannot approve system task cancellation",!WorkTaskWorkflowPolicy.CanDecide(task,task.Workspace,9,2,WorkOperationalKind.Cancel));
        var request=new WorkTaskOperationalRequest{Kind=WorkOperationalKind.Cancel,Status=WorkOperationalStatus.Pending,OriginalStatus=task.Status,OriginalAssigneeEmployeeId=task.AssignedToEmployeeId,Reason="Đã xác nhận hủy"};
        WorkTaskWorkflowPolicy.ApplyApproved(task,request);
        check("Authorized cancellation does not require a fake creator",task.Status==WorkTaskStatus.Cancelled);
        check("Creator FK is optional for system assignment",db.Model.FindEntityType(typeof(WorkTask))!.FindProperty(nameof(WorkTask.CreatedByEmployeeId))!.IsNullable);
        check("Actual assignment account is persisted",db.Model.FindEntityType(typeof(WorkTask))!.FindProperty(nameof(WorkTask.CreatedByUserId))!.GetMaxLength()==450);
        check("History preserves account with optional employee",db.Model.FindEntityType(typeof(WorkTaskHistory))!.FindProperty(nameof(WorkTaskHistory.ActorEmployeeId))!.IsNullable && db.Model.FindEntityType(typeof(WorkTaskHistory))!.FindProperty(nameof(WorkTaskHistory.ActorUserId))!=null);
        var sql=SystemWorkAccess.Readable(db,"admin-a").ToQueryString();
        check("System work authorization is applied in SQL",sql.Contains("CreatedByUserId") && sql.Contains("Privacy") && sql.Contains("WorkspaceId"));
        foreach(var endpoint in EndpointRegistryV2.All.Where(e=>e.Controller=="SystemWork"))
            check("System endpoint requires singleton administrator: "+endpoint.Key,EndpointRegistryV2.Template(endpoint).SuperAdminBoundary);
        check("Every MVC declaration is registered",EndpointRegistryV2.DiscoverMvcDeclarations().SequenceEqual(EndpointRegistryV2.All.Select(e=>e.Key).Order(StringComparer.Ordinal)));

        var today=new DateOnly(2026,12,14);
        WorkSchedule Day(DateOnly date)=>new(){WorkDate=date,IsDayOff=true,BranchId=1,EmployeeId=2};
        WorkSchedulePlanner.Change Change(WorkSchedule? before,WorkSchedule? after)=>new(before,after);
        check("Level2 past edit accepts a past creation",SchedulePastEditAccess.EntirelyPast([Change(null,Day(today.AddDays(-1)))],today));
        check("Level2 past edit accepts a past deletion",SchedulePastEditAccess.EntirelyPast([Change(Day(today.AddDays(-1)),null)],today));
        check("Level2 past edit cannot move a future row to the past",!SchedulePastEditAccess.EntirelyPast([Change(Day(today.AddDays(1)),Day(today.AddDays(-1)))],today));
        check("Level2 past edit cannot move a past row to today",!SchedulePastEditAccess.EntirelyPast([Change(Day(today.AddDays(-1)),Day(today))],today));
        check("Mixed past and future batch cannot use level2 shortcut",!SchedulePastEditAccess.EntirelyPast([Change(null,Day(today.AddDays(-1))),Change(null,Day(today.AddDays(1)))],today));
        check("Empty plan never grants past editing authority",!SchedulePastEditAccess.EntirelyPast([],today));
        var shift=new WorkSchedule{WorkDate=today.AddDays(-1),Configuration="{\"periods\":[{\"start\":\"20:00\",\"end\":\"08:00\",\"startDay\":0,\"endDay\":1}]}"};
        check("Past shortcut cannot edit an overnight shift reaching today",!SchedulePastEditAccess.EntirelyPast([Change(shift,shift)],today));
        shift.WorkDate=today.AddDays(-2);
        check("Completed overnight shift in the past is eligible",SchedulePastEditAccess.EntirelyPast([Change(shift,shift)],today));
    }
}
