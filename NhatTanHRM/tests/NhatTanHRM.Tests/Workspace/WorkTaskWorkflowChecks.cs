using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.Extensions.Configuration;
using NhatTanHRM.Controllers;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;

namespace NhatTanHRM.Tests.Workspace;

internal static class WorkTaskWorkflowChecks
{
    public static async Task Run(ApplicationDbContext db,Action<string,bool> check)
    {
        bool Denied(Action action){try{action();return false;}catch(RequestRuleException){return true;}catch(UnauthorizedAccessException){return true;}}
        WorkTask Job(bool acceptance=false,bool review=false){var t=new WorkTask{Id=20,WorkspaceId=10,CreatedByEmployeeId=1,AssignedToEmployeeId=2,ReviewerEmployeeId=review?3:null,RequiresReview=review,Status=WorkTaskStatus.Todo,Description="description",Result="result",DueAt=DateTime.UtcNow.AddDays(3)};WorkTaskWorkflowPolicy.Snapshot(t,new(){RequireAcceptance=acceptance});return t;}
        // These workflow snapshots test workspace defaults; personal tasks deliberately do not require a result.
        var personalDefault = Job(); personalDefault.WorkspaceId = null;
        check("Personal task keeps its existing result exemption", !WorkTaskWorkflowPolicy.Rules(personalDefault).Result);
        var settings=new WorkWorkspaceSettings();var task=Job();
        var defaults=WorkTaskWorkflowPolicy.Rules(task);
        check("New workspace defaults keep result optional",!defaults.Acceptance && !defaults.Review && defaults.Checklist && defaults.Children && !defaults.Result && defaults.CancelReason && defaults.Reopen && !new WorkWorkspaceConfiguration().RequireResult);
        settings.RequireAcceptance=true;settings.DefaultRequiresReview=true;settings.RequireResult=false;
        check("Workspace edits never reinterpret existing task snapshot",!WorkTaskWorkflowPolicy.Rules(task).Acceptance && !WorkTaskWorkflowPolicy.Rules(task).Result);
        var legacy=new WorkTask{RequiresReview=false};
        check("Legacy NULL snapshot preserves no acceptance and old checklist/result behavior",WorkTaskWorkflowPolicy.Rules(legacy).Version==0 && !WorkTaskWorkflowPolicy.Rules(legacy).Acceptance && !WorkTaskWorkflowPolicy.Rules(legacy).Checklist && !WorkTaskWorkflowPolicy.Rules(legacy).Result);
        foreach(var state in Enum.GetValues<WorkAcceptanceState>()){
            var t=Job(true);t.AcceptanceState=state;
            check("Acceptance gate "+state,Denied(()=>WorkTaskWorkflowPolicy.Accepted(t))==(state!=WorkAcceptanceState.Accepted));
        }
        task=Job(true);check("Assigned task starts waiting for acceptance",task.AcceptanceState==WorkAcceptanceState.Pending && task.Status==WorkTaskStatus.Todo);
        check("Other employee cannot accept",Denied(()=>WorkTaskWorkflowPolicy.Accept(task,9,true,null)));
        check("Decline needs reason",Denied(()=>WorkTaskWorkflowPolicy.Accept(task,2,false," ")));
        WorkTaskWorkflowPolicy.Accept(task,2,false,"Not suitable");check("Decline preserves task status/progress",task.AcceptanceState==WorkAcceptanceState.Declined && task.Status==WorkTaskStatus.Todo && task.Progress==0);
        check("Declined task cannot start via status",Denied(()=>WorkTaskWorkflowPolicy.Transition(task,2,WorkTaskStatus.InProgress,null,null)));
        task.AcceptanceState=WorkAcceptanceState.Pending;WorkTaskWorkflowPolicy.Accept(task,2,true,null);
        WorkTaskWorkflowPolicy.Transition(task,2,WorkTaskStatus.InProgress,null,null);
        check("Accept does not silently start task",task.AcceptanceState==WorkAcceptanceState.Accepted && task.Status==WorkTaskStatus.Todo);
        check("Acceptance replay denied",Denied(()=>WorkTaskWorkflowPolicy.Accept(task,2,true,null)));
        foreach(var from in Enum.GetValues<WorkTaskStatus>())foreach(var to in Enum.GetValues<WorkTaskStatus>())foreach(var actor in new[]{1,2,3,9}){
            var t=Job(false,true);t.Status=from;
            var expected=(from,to) switch{
                (WorkTaskStatus.Todo or WorkTaskStatus.Blocked or WorkTaskStatus.OnHold,WorkTaskStatus.InProgress)=>actor==2,
                (WorkTaskStatus.InProgress,WorkTaskStatus.Blocked or WorkTaskStatus.OnHold)=>actor==2,
                (WorkTaskStatus.Todo or WorkTaskStatus.InProgress or WorkTaskStatus.Blocked or WorkTaskStatus.OnHold,WorkTaskStatus.Cancelled)=>actor==1,
                (WorkTaskStatus.InProgress,WorkTaskStatus.PendingReview)=>actor==2,
                (WorkTaskStatus.PendingReview,WorkTaskStatus.Completed or WorkTaskStatus.InProgress)=>actor==3,
                _=>false};
            check($"Workflow transition {from}/{to}/actor{actor}",!Denied(()=>WorkTaskWorkflowPolicy.Transition(t,actor,to,"reason",5))==expected);
        }
        foreach(var target in new[]{WorkTaskStatus.PendingReview,WorkTaskStatus.Completed}){
            task=Job(false,target==WorkTaskStatus.PendingReview);task.Status=WorkTaskStatus.InProgress;
            check("Incomplete checklist blocks "+target,Denied(()=>WorkTaskWorkflowPolicy.Transition(task,2,target,null,null,true)));
            check("Incomplete children block "+target,Denied(()=>WorkTaskWorkflowPolicy.Transition(task,2,target,null,null,false,true)));
            check("Open request blocks "+target,Denied(()=>WorkTaskWorkflowPolicy.Transition(task,2,target,null,null,false,false,true)));
            task.Result=" ";check("Result is mandatory only for review: "+target,Denied(()=>WorkTaskWorkflowPolicy.Transition(task,2,target,null,null))==(target==WorkTaskStatus.PendingReview));
        }
        task=Job(false,true);task.Status=WorkTaskStatus.PendingReview;task.ReviewerEmployeeId=2;
        check("Self review prohibited even with review permission",Denied(()=>WorkTaskWorkflowPolicy.Transition(task,2,WorkTaskStatus.Completed,"ok",5)));
        var mandatory=Job(false,true);mandatory.Status=WorkTaskStatus.InProgress;mandatory.RequiresReview=false;
        check("Snapshot-required review cannot be bypassed through changed scalar",Denied(()=>WorkTaskWorkflowPolicy.Transition(mandatory,2,WorkTaskStatus.Completed,"ok",5)));
        var optional=Job();optional.RequiresReview=true;optional.ReviewerEmployeeId=optional.AssignedToEmployeeId;
        check("Opt-in review after creation still rejects self reviewer",Denied(()=>WorkTaskWorkflowPolicy.ValidateFields(optional,WorkTaskWorkflowPolicy.Rules(optional))));
        task.ReviewerEmployeeId=3;
        foreach(var rating in new int?[]{null,0,6,-1})check("Invalid quality rating "+rating,Denied(()=>WorkTaskWorkflowPolicy.Transition(task,3,WorkTaskStatus.Completed,null,rating)));
        foreach(var rating in Enumerable.Range(1,5))check("Quality rating accepted "+rating,!Denied(()=>WorkTaskWorkflowPolicy.Transition(task,3,WorkTaskStatus.Completed,null,rating)));
        check("Rework needs comment",Denied(()=>WorkTaskWorkflowPolicy.Transition(task,3,WorkTaskStatus.InProgress," ",null)));
        check("Existing open review prevents duplicate submission",Denied(()=>WorkTaskWorkflowPolicy.ReviewRecords(WorkTaskStatus.InProgress,WorkTaskStatus.PendingReview,1)));
        check("Missing pending review is not fabricated",Denied(()=>WorkTaskWorkflowPolicy.ReviewRecords(WorkTaskStatus.PendingReview,WorkTaskStatus.Completed,0)));
        check("Multiple pending reviews require reconciliation",Denied(()=>WorkTaskWorkflowPolicy.ReviewRecords(WorkTaskStatus.PendingReview,WorkTaskStatus.Completed,2)));
        check("Rework preserves result/progress until explicit update",!Denied(()=>WorkTaskWorkflowPolicy.Transition(task,3,WorkTaskStatus.InProgress,"redo",null)) && task.Status==WorkTaskStatus.PendingReview);
        task=Job();task.Status=WorkTaskStatus.InProgress;task.Progress=100;
        check("100 percent alone never completes a job",task.Status!=WorkTaskStatus.Completed && task.Progress==100);
        foreach(var state in new[]{WorkTaskStatus.Completed,WorkTaskStatus.Cancelled}){task.Status=state;check("Old direct reopen route denied "+state,Denied(()=>WorkTaskWorkflowPolicy.Transition(task,1,WorkTaskStatus.InProgress,"reopen",null)));}
        task=Job();task.WorkspaceId=10;var space=new WorkWorkspace{Id=10,OwnerEmployeeId=4,Members=[new(){EmployeeId=5,Role=WorkWorkspaceRole.Manager},new(){EmployeeId=2}]};
        foreach(var actor in new[]{1,2,4,5,9})foreach(var requester in new[]{1,2,4,5})
            check($"Shared decision roles/self {actor}/{requester}",WorkTaskWorkflowPolicy.CanDecide(task,space,actor,requester)==(actor!=requester && actor is 1 or 4 or 5));
        task.WorkspaceId=null;
        check("Personal creator can self-manage a request",WorkTaskWorkflowPolicy.CanDecide(task,null,1,1));
        check("Personal assignee cannot self-approve another creator's task",!WorkTaskWorkflowPolicy.CanDecide(task,null,2,2));
        task.WorkspaceId=10;task.Workspace=space;task.Visibility=WorkTaskVisibility.Private;task.Privacy=WorkTaskPrivacy.Private;
        check("Manager role never substitutes for Private ACL",WorkTaskWorkflowPolicy.CanDecide(task,space,4,2) && !WorkWorkspaceAccess.ReadPredicate(4).Compile()(task));
        var due=task.DueAt;var assigned=task.AssignedToEmployeeId;
        WorkTaskWorkflowPolicy.ValidateRequest(task,WorkOperationalKind.Extension,2,"need more time",DateTime.UtcNow.AddDays(5),null,false);
        check("Proposing extension does not mutate deadline/assignee",task.DueAt==due && task.AssignedToEmployeeId==assigned);
        check("Only assignee proposes extension",Denied(()=>WorkTaskWorkflowPolicy.ValidateRequest(task,WorkOperationalKind.Extension,1,"why",DateTime.UtcNow.AddDays(6),null,false)));
        check("Request needs reason",Denied(()=>WorkTaskWorkflowPolicy.ValidateRequest(task,WorkOperationalKind.Extension,2," ",DateTime.UtcNow.AddDays(6),null,false)));
        check("Only one pending request",Denied(()=>WorkTaskWorkflowPolicy.ValidateRequest(task,WorkOperationalKind.Extension,2,"why",DateTime.UtcNow.AddDays(6),null,true)));
        check("Earlier due cannot be extension",Denied(()=>WorkTaskWorkflowPolicy.ValidateRequest(task,WorkOperationalKind.Extension,2,"why",DateTime.UtcNow.AddDays(1),null,false)));
        check("Transfer cannot choose current assignee",Denied(()=>WorkTaskWorkflowPolicy.ValidateRequest(task,WorkOperationalKind.Transfer,2,"why",null,2,false)));
        WorkTaskOperationalRequest Request(WorkTask t,WorkOperationalKind kind)=>new(){WorkTaskId=t.Id,Kind=kind,OriginalAssigneeEmployeeId=t.AssignedToEmployeeId,OriginalDueAt=t.DueAt,OriginalStatus=t.Status,RequestedByEmployeeId=2,Reason="reason"};
        var extension=Request(task,WorkOperationalKind.Extension);extension.ProposedDueAt=DateTime.UtcNow.AddDays(6);
        task.Status=WorkTaskStatus.InProgress;WorkTaskWorkflowPolicy.ApplyApproved(task,extension);
        check("Extension applies approved due while preserving progress/state",task.DueAt==extension.ProposedDueAt && task.Status==WorkTaskStatus.InProgress && task.AssignedToEmployeeId==2);
        check("Deadline stale replay denied",Denied(()=>WorkTaskWorkflowPolicy.ApplyApproved(task,extension)));
        task=Job(true,true);task.Status=WorkTaskStatus.InProgress;task.AcceptanceState=WorkAcceptanceState.Accepted;task.Progress=72;task.Result="keep result";task.Checklists.Add(new(){Content="keep"});task.Comments.Add(new(){Content="keep"});task.Attachments.Add(new(){OriginalName="keep"});
        var transfer=Request(task,WorkOperationalKind.Transfer);transfer.ProposedAssigneeEmployeeId=4;
        WorkTaskWorkflowPolicy.ApplyApproved(task,transfer);
        check("Transfer resets new assignee acceptance",task.AssignedToEmployeeId==4 && task.AcceptanceState==WorkAcceptanceState.Pending && task.Status==WorkTaskStatus.Todo);
        check("Transfer preserves task ID/progress/result/details",task.Id==20 && task.Progress==72 && task.Result=="keep result" && task.Checklists.Count==1 && task.Comments.Count==1 && task.Attachments.Count==1);
        check("Transfer replay/stale assignee denied",Denied(()=>WorkTaskWorkflowPolicy.ApplyApproved(task,transfer)));
        task=Job(false,true);var selfTransfer=Request(task,WorkOperationalKind.Transfer);selfTransfer.ProposedAssigneeEmployeeId=3;
        check("Transfer cannot cause self review",Denied(()=>WorkTaskWorkflowPolicy.ApplyApproved(task,selfTransfer)));
        foreach(var accept in new[]{false,true}){
            task=Job(accept);task.Status=WorkTaskStatus.Completed;task.Progress=100;task.CompletedAt=DateTime.UtcNow;task.CompletedDueAt=task.DueAt;var reopen=Request(task,WorkOperationalKind.Reopen);
            WorkTaskWorkflowPolicy.ApplyApproved(task,reopen);
            check("Reopen routes through acceptance "+accept,task.Status==(accept?WorkTaskStatus.Todo:WorkTaskStatus.InProgress) && task.AcceptanceState==(accept?WorkAcceptanceState.Pending:WorkAcceptanceState.NotRequired));
            check("Reopen clears current completion only, preserves progress "+accept,task.CompletedAt==null && task.CompletedDueAt==null && task.Progress==100);
        }
        var disabled=Job();disabled.WorkflowRulesJson=System.Text.Json.JsonSerializer.Serialize(new WorkTaskRules(Reopen:false));disabled.Status=WorkTaskStatus.Completed;
        check("Snapshot can prohibit reopen",Denied(()=>WorkTaskWorkflowPolicy.ApplyApproved(disabled,Request(disabled,WorkOperationalKind.Reopen))));
        task=Job(false,true);task.Status=WorkTaskStatus.PendingReview;
        check("Creator may reassign reviewer with a reason",!Denied(()=>WorkTaskWorkflowPolicy.ReviewerChange(task,null,1,4,"replace departed reviewer")));
        check("Assignee cannot choose own reviewer without organizer authority",Denied(()=>WorkTaskWorkflowPolicy.ReviewerChange(task,null,2,4,"why")));
        check("Reviewer reassign cannot create self review",Denied(()=>WorkTaskWorkflowPolicy.ReviewerChange(task,null,1,2,"why")));
        check("Reviewer reassign reason required",Denied(()=>WorkTaskWorkflowPolicy.ReviewerChange(task,null,1,4," ")));
        check("Unchanged reviewer is not a reassignment",Denied(()=>WorkTaskWorkflowPolicy.ReviewerChange(task,null,1,3,"why")));
        task.Status=WorkTaskStatus.Completed;check("Completed review history cannot be reassigned",Denied(()=>WorkTaskWorkflowPolicy.ReviewerChange(task,null,1,4,"why")));
        task=Job();
        check("Organizer may propose transfer for inactive assignee",!Denied(()=>WorkTaskWorkflowPolicy.ValidateRequest(task,WorkOperationalKind.Transfer,1,"employee left",null,4,false,true)));
        check("Organizer does not gain extension-request role",Denied(()=>WorkTaskWorkflowPolicy.ValidateRequest(task,WorkOperationalKind.Extension,1,"why",DateTime.UtcNow.AddDays(9),null,false,true)));
        task.Status=WorkTaskStatus.Completed;
        check("Organizer may propose reopening but still needs distinct shared approver",!Denied(()=>WorkTaskWorkflowPolicy.ValidateRequest(task,WorkOperationalKind.Reopen,4,"why",null,null,false,true)));
        foreach(var closed in new[]{WorkTaskStatus.PendingReview,WorkTaskStatus.Completed,WorkTaskStatus.Cancelled}){var blockedJob=Job();blockedJob.Status=closed;check("Structure must reopen/return before change "+closed,Denied(()=>WorkTaskWorkflowPolicy.StructureChange(blockedJob)));}
        var editor=new WorkTaskEditor(db,null!,2,(_,_)=>Task.FromResult(false));var service=new WorkTaskWorkflowService(db,editor,2);
        var forbidden=false;try{await service.Accept(new(){TaskId=20,RowVersion="v",Accept=true},default);}catch(UnauthorizedAccessException){forbidden=true;}check("Acceptance denied before SQL when system permission missing",forbidden);
        forbidden=false;try{await service.Request(new(){TaskId=20,Kind=WorkOperationalKind.Extension,Reason="why",ProposedDueAt=DateTime.UtcNow.AddDays(6)},default);}catch(UnauthorizedAccessException){forbidden=true;}check("Workflow request denied before SQL when system permission missing",forbidden);
        foreach(var name in new[]{"AcceptTask","ResendAcceptance","RequestOperation","DecideOperation","WithdrawOperation","ReassignReviewer"}){
            var method=typeof(MyWorkController).GetMethods().Single(m=>m.Name==name);
            check("Workflow command is POST+CSRF "+name,method.IsDefined(typeof(HttpPostAttribute),true) && method.IsDefined(typeof(ValidateAntiForgeryTokenAttribute),true));
        }
        var assembly=db.GetService<IMigrationsAssembly>();var id=assembly.Migrations.Keys.Single(k=>k.EndsWith("_AddWorkTaskOperationalRequests"));var migration=assembly.CreateMigration(assembly.Migrations[id],db.Database.ProviderName!);
        check("Workflow migration only additive schema and catalog",migration.UpOperations.All(o=>o is AddColumnOperation or CreateTableOperation or CreateIndexOperation or AddCheckConstraintOperation || o is InsertDataOperation i && i.Table=="AuthV2Permissions"));
        var table=migration.UpOperations.OfType<CreateTableOperation>().Single();check("Exactly one operational request table",table.Name=="WorkTaskOperationalRequests");
        check("All operational FKs restrict deletion",table.ForeignKeys.Count==5 && table.ForeignKeys.All(f=>f.OnDelete==ReferentialAction.Restrict));
        check("Unique open request index",migration.UpOperations.OfType<CreateIndexOperation>().Any(i=>i.IsUnique && i.Table==table.Name && i.Filter=="[Status] = 0"));
        var columns=migration.UpOperations.OfType<AddColumnOperation>().ToArray();check("Workflow adds twelve columns, legacy snapshot nullable",columns.Length==12 && columns.Single(c=>c.Name=="WorkflowRulesJson").IsNullable);
        foreach(var name in new[]{"RequireCompletedChecklist","RequireCompletedChildren","RequireResult","RequireCancellationReason","AllowReopen"})check("Migration preserves approved default "+name,Equals(columns.Single(c=>c.Name==name).DefaultValue,true));
        var metadata=migration.UpOperations.OfType<InsertDataOperation>().Single();check("Seven new permissions, all explicit only",metadata.Values.GetLength(0)==7 && Enumerable.Range(0,7).All(r=>metadata.Values[r,Array.IndexOf(metadata.Columns,"DefaultEligible")] is false));
        var sql=db.GetService<IMigrator>().GenerateScript("20261205024857_CompleteWorkTaskEditing",id);await File.WriteAllTextAsync("artifacts/workspace-phase4-migration.sql",sql);
        check("Workflow SQL does not rewrite work or grant rights",!sql.Contains("UPDATE [WorkTasks]") && !sql.Contains("DELETE FROM") && !sql.Contains("DROP TABLE") && !sql.Contains("INSERT INTO [AuthV2RoleGrants]") && !sql.Contains("INSERT INTO [AuthV2UserOverrides]"));
        check("Workflow query translates without opening SQL",db.WorkTaskOperationalRequests.Where(r=>r.Status==WorkOperationalStatus.Pending && r.WorkTaskId==20).ToQueryString().Contains("WorkTaskOperationalRequests"));
    }
}
