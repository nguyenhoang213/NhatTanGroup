using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.AuthorizationV2;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;
using NhatTanHRM.Services.AuthorizationV2;
using NhatTanHRM.Services.AuthorizationV2.Endpoints;

namespace NhatTanHRM.Tests.AuthorizationV2;

static class WorkDeadlineInlineChecks
{
    public static async Task Run(Action<string,bool> check)
    {
        await using var db=new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase("inline-deadline-"+Guid.NewGuid()).Options,new HttpContextAccessor());
        var oldDue=new DateTime(2026,12,16,17,0,0);
        db.WorkTasks.Add(new(){Id=1,Code="INLINE-1",Title="Giữ nguyên tên",Description="Giữ nguyên mô tả",CreatedByEmployeeId=1,AssignedToEmployeeId=2,DueAt=oldDue,
            StartAt=new(2026,12,14,9,0,0),Status=WorkTaskStatus.InProgress,Progress=35,Priority=WorkTaskPriority.High,RowVersion=[1]});
        await db.SaveChangesAsync();db.ChangeTracker.Clear();
        WorkTaskDeadlineModel Form(DateTime? value,string version="AQ==")=>new(){Id=1,RowVersion=version,DueAt=value};
        async Task<bool> Reject(int actor,WorkTaskDeadlineModel form,bool allowEdit=true){
            try{await new WorkTaskEditor(db,null!,actor,(code,_)=>Task.FromResult(code!="PersonalWorkTasks.Edit" || allowEdit)).SetDeadline(form,default);return false;}
            catch(Exception error) when(error is UnauthorizedAccessException or RequestRuleException or DbUpdateConcurrencyException){return true;}
            finally{db.ChangeTracker.Clear();}
        }
        var next=new DateTime(2026,12,17,18,30,0);
        check("Inline deadline denies assignee even with edit permission",await Reject(2,Form(next)));
        check("Inline deadline requires edit permission for creator",await Reject(1,Form(next),false));
        check("Inline deadline rejects stale task version",await Reject(1,Form(next,"stale")));
        check("Inline deadline rejects a date before task start",await Reject(1,Form(new(2026,12,13,8,0,0))));
        check("Rejected edits leave stored date and history untouched",(await db.WorkTasks.AsNoTracking().SingleAsync()).DueAt==oldDue && !await db.WorkTaskHistories.AnyAsync());
        await new WorkTaskEditor(db,null!,1,(_,_)=>Task.FromResult(true)).SetDeadline(Form(next),default);db.ChangeTracker.Clear();
        var task=await db.WorkTasks.AsNoTracking().SingleAsync();
        check("Creator updates only deadline on an in-progress task",task.DueAt==next && task.Title=="Giữ nguyên tên" && task.Description=="Giữ nguyên mô tả" && task.AssignedToEmployeeId==2 && task.Status==WorkTaskStatus.InProgress && task.Progress==35 && task.Priority==WorkTaskPriority.High);
        var history=await db.WorkTaskHistories.AsNoTracking().SingleAsync();
        check("Deadline history records actor and both timestamps",history.ActorEmployeeId==1 && history.Action=="DeadlineChanged" && history.BeforeJson!.Contains("2026-12-16T17:00:00") && history.AfterJson!.Contains("2026-12-17T18:30:00"));
        await new WorkTaskEditor(db,null!,1,(_,_)=>Task.FromResult(true)).SetDeadline(Form(next),default);db.ChangeTracker.Clear();
        check("Unchanged deadline does not add duplicate history",await db.WorkTaskHistories.CountAsync()==1);
        foreach(var status in new[]{WorkTaskStatus.Completed,WorkTaskStatus.Cancelled,WorkTaskStatus.PendingReview}){
            var current=await db.WorkTasks.SingleAsync();current.Status=status;await db.SaveChangesAsync();db.ChangeTracker.Clear();
            check("Inline deadline preserves workflow state restriction "+status,await Reject(1,Form(next.AddDays(1))));
        }
        var edit=await db.WorkTasks.SingleAsync();edit.Status=WorkTaskStatus.InProgress;await db.SaveChangesAsync();db.ChangeTracker.Clear();
        db.WorkTaskOperationalRequests.Add(new(){Id=1,WorkTaskId=1,RequestedByEmployeeId=2,Kind=WorkOperationalKind.Extension,Status=WorkOperationalStatus.Pending,Reason="Đang chờ xử lý"});
        await db.SaveChangesAsync();db.ChangeTracker.Clear();
        check("Open operational request blocks direct deadline change",await Reject(1,Form(next.AddDays(1))));
        var request=await db.WorkTaskOperationalRequests.SingleAsync();request.Status=WorkOperationalStatus.Approved;await db.SaveChangesAsync();db.ChangeTracker.Clear();
        edit=await db.WorkTasks.SingleAsync();edit.WorkflowRulesJson=System.Text.Json.JsonSerializer.Serialize(new WorkTaskRules(Deadline:true));await db.SaveChangesAsync();db.ChangeTracker.Clear();
        check("Required deadline cannot be cleared",await Reject(1,Form(null)));
        edit=await db.WorkTasks.SingleAsync();edit.WorkflowRulesJson=null;await db.SaveChangesAsync();db.ChangeTracker.Clear();
        await new WorkTaskEditor(db,null!,1,(_,_)=>Task.FromResult(true)).SetDeadline(Form(null),default);db.ChangeTracker.Clear();
        check("Creator can remove an optional deadline",(await db.WorkTasks.AsNoTracking().SingleAsync()).DueAt==null);

        var workspace=new WorkWorkspace{Id=10,Name="RAM",OwnerEmployeeId=3,Settings=new(){MembersCanEditTasks=true,MembersCanViewAllTasks=true},Members=[new(){EmployeeId=1},new(){EmployeeId=2}]};
        db.WorkWorkspaces.Add(workspace);edit=await db.WorkTasks.SingleAsync();edit.WorkspaceId=10;edit.Privacy=WorkTaskPrivacy.Public;await db.SaveChangesAsync();db.ChangeTracker.Clear();
        var endpoint=EndpointRegistryV2.Find("MyWork","SetDeadline","POST")!;
        var resolver=new EndpointResourceResolverV2(db);
        AccountStateV2 Actor(int id)=>new("actor-"+id,true,null,1,true,false,id,true,1,1);
        var args=new Dictionary<string,object?>{{"model",Form(next)}};
        var result=await resolver.ResolveAsync(endpoint,args,Actor(1),default);
        check("Endpoint resolves existing edit permission for creator",result.Guard==true && result.Permissions.Contains("PersonalWorkTasks.Edit"));
        result=await resolver.ResolveAsync(endpoint,args,Actor(3),default);
        check("Workspace owner cannot replace deadline creator",result.Guard==false);
        workspace=await db.WorkWorkspaces.Include(w=>w.Settings).SingleAsync();workspace.Settings.MembersCanEditTasks=false;await db.SaveChangesAsync();db.ChangeTracker.Clear();
        check("Workspace edit capability still applies to creator",await Reject(1,Form(next)));
        workspace=await db.WorkWorkspaces.Include(w=>w.Settings).SingleAsync();workspace.Settings.MembersCanEditTasks=true;workspace.IsArchived=true;await db.SaveChangesAsync();db.ChangeTracker.Clear();
        check("Archived workspace rejects direct deadline update",await Reject(1,Form(next)));
        check("Inline deadline tests use RAM only",db.Database.ProviderName=="Microsoft.EntityFrameworkCore.InMemory");
    }
}
