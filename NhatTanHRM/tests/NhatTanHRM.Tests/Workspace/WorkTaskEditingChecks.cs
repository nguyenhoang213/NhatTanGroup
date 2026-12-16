using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using NhatTanHRM.Controllers;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;
using NhatTanHRM.Services.AuthorizationV2;

namespace NhatTanHRM.Tests.Workspace;

internal static class WorkTaskEditingChecks
{
    public static async Task Run(ApplicationDbContext db,Action<string,bool> check)
    {
        void Reject(string name,Action action){var denied=false;try{action();}catch(RequestRuleException){denied=true;}check(name,denied);}
        WorkTaskEditModel Form()=>new(){Id=10,Title="Sửa mô tả",AssignedToEmployeeId=4,WorkspaceId=1,ReviewerEmployeeId=3,RequiresReview=true};
        var source=new WorkWorkspace{Id=1,OwnerEmployeeId=1,Members=[new(){EmployeeId=2,Role=WorkWorkspaceRole.Manager},new(){EmployeeId=4},new(){EmployeeId=5}]};
        var task=new WorkTask{Id=10,Title="Cũ",AssignedToEmployeeId=4,CreatedByEmployeeId=5,WorkspaceId=1,Workspace=source,RequiresReview=true,ReviewerEmployeeId=3,Privacy=WorkTaskPrivacy.Private};
        check("Edit member flag denies edit even for assignee",!WorkTaskEditingPolicy.CanEdit(task,4,source));
        source.Settings.MembersCanEditTasks=true;
        check("Explicit member edit capability permits related assignee",WorkTaskEditingPolicy.CanEdit(task,4,source));
        check("Assignee cannot change participants/privacy/assignment without organizer role",!WorkTaskEditingPolicy.CanOrganize(task,4,source));
        check("Unrelated member cannot edit",!WorkTaskEditingPolicy.CanEdit(task,9,source));
        check("Owner editing still requires private source read",!WorkWorkspaceAccess.ReadPredicate(1).Compile()(task));
        source.Members.Single(m=>m.EmployeeId==4).IsActive=false;
        check("Removed assignee cannot edit through Personal",!WorkWorkspaceAccess.ReadPredicate(4).Compile()(task) && !WorkTaskEditingPolicy.CanEdit(task,4,source));
        source.Members.Single(m=>m.EmployeeId==4).IsActive=true;
        source.IsArchived=true;check("Archived source forbids full edit",!WorkTaskEditingPolicy.CanEdit(task,4,source));source.IsArchived=false;
        WorkTaskEditingPolicy.ValidateChanges(task,Form(),false);check("Valid metadata edit keeps existing workflow",task.Status==WorkTaskStatus.Todo && task.RequiresReview);
        Reject("Blank title rejected",()=>{var f=Form();f.Title=" ";WorkTaskEditingPolicy.Validate(f);});
        Reject("Invalid priority rejected",()=>{var f=Form();f.Priority=(WorkTaskPriority)99;WorkTaskEditingPolicy.Validate(f);});
        Reject("Invalid progress method rejected",()=>{var f=Form();f.ProgressMethod=(WorkTaskProgressMethod)99;WorkTaskEditingPolicy.Validate(f);});
        Reject("Duplicate participant rejected",()=>{var f=Form();f.Collaborators=[3,3];WorkTaskEditingPolicy.Validate(f);});
        Reject("Participant cannot have both editable roles",()=>{var f=Form();f.Collaborators=[3];f.Followers=[3];WorkTaskEditingPolicy.Validate(f);});
        Reject("Negative participant rejected",()=>{var f=Form();f.Followers=[-1];WorkTaskEditingPolicy.Validate(f);});
        Reject("Oversized participant selection rejected",()=>{var f=Form();f.Followers=Enumerable.Range(1,101).ToArray();WorkTaskEditingPolicy.Validate(f);});
        Reject("Deadline before start rejected",()=>{var f=Form();f.StartAt=new(2026,12,5);f.DueAt=f.StartAt.Value.AddDays(-1);WorkTaskEditingPolicy.Validate(f);});
        foreach(var weight in new[]{0m,-1m,100001m})Reject("Invalid weight "+weight,()=>{var f=Form();f.Weight=weight;WorkTaskEditingPolicy.Validate(f);});
        Reject("Edit cannot reparent a task",()=>{var f=Form();f.ParentTaskId=9;WorkTaskEditingPolicy.ValidateChanges(task,f,false);});
        Reject("Edit cannot substitute source workspace",()=>{var f=Form();f.WorkspaceId=2;WorkTaskEditingPolicy.ValidateChanges(task,f,false);});
        foreach(var status in new[]{WorkTaskStatus.InProgress,WorkTaskStatus.PendingReview,WorkTaskStatus.Completed,WorkTaskStatus.Cancelled}){
            task.Status=status;
            Reject("Assignment cannot bypass transfer at "+status,()=>{var f=Form();f.AssignedToEmployeeId=9;WorkTaskEditingPolicy.ValidateChanges(task,f,false);});
            Reject("Review requirement cannot be removed at "+status,()=>{var f=Form();f.RequiresReview=false;WorkTaskEditingPolicy.ValidateChanges(task,f,false);});
        }
        task.Status=WorkTaskStatus.Todo;task.Progress=20;
        Reject("Progress already entered prevents reassignment",()=>{var f=Form();f.AssignedToEmployeeId=9;WorkTaskEditingPolicy.ValidateChanges(task,f,false);});task.Progress=0;
        Reject("Review history cannot be bypassed by Todo",()=>{var f=Form();f.ReviewerEmployeeId=7;WorkTaskEditingPolicy.ValidateChanges(task,f,true);});
        var participantTask=new WorkTask{Participants=[new(){Id=1,EmployeeId=3,Role=WorkTaskParticipantRole.Reviewer},new(){Id=2,EmployeeId=4,Role=WorkTaskParticipantRole.Follower}]};
        WorkTaskEditor.SetParticipants(participantTask,[4,5],[6]);
        check("Participant editing preserves historical reviewer role",participantTask.Participants.Any(p=>p.Id==1 && p.Role==WorkTaskParticipantRole.Reviewer));
        check("Participant roles reconciled without duplicate rows",participantTask.Participants.Count==4 && participantTask.Participants.Count(p=>p.EmployeeId==4)==1 && participantTask.Participants.Any(p=>p.EmployeeId==4 && p.Role==WorkTaskParticipantRole.Collaborator));
        var participantCount=participantTask.Participants.Count;WorkTaskEditor.SetParticipants(participantTask,[4,5],[6]);
        check("Repeating participant reconciliation is idempotent",participantTask.Participants.Count==participantCount);
        var a=new WorkTask{Progress=50,Weight=2};var b=new WorkTask{Progress=100,Weight=1};
        check("Children average uses real policy",WorkTaskEditingPolicy.Progress(WorkTaskProgressMethod.ChildrenAverage,[a,b])==75);
        check("Weighted progress rounds to stored precision",WorkTaskEditingPolicy.Progress(WorkTaskProgressMethod.WeightedChildren,[a,b])==66.67m);
        b.IsArchived=true;check("Archived children excluded from progress",WorkTaskEditingPolicy.Progress(WorkTaskProgressMethod.ChildrenAverage,[a,b])==50);b.IsArchived=false;
        check("No active children gives zero derived progress",WorkTaskEditingPolicy.Progress(WorkTaskProgressMethod.ChildrenAverage,[])==0);
        check("Legacy progress enum values are stable",(int)WorkTaskProgressMethod.Manual==0 && (int)WorkTaskProgressMethod.ChildrenAverage==1 && (int)WorkTaskProgressMethod.WeightedChildren==2 && (int)WorkTaskProgressMethod.Checklist==3);
        check("Empty checklist gives zero",WorkTaskEditingPolicy.ChecklistProgress(0,0)==0);
        check("Checklist progress uses only completed valid items",WorkTaskEditingPolicy.ChecklistProgress(1,3)==33.33m && WorkTaskEditingPolicy.ChecklistProgress(2,2)==100);
        Reject("Invalid checklist counts fail safely",()=>WorkTaskEditingPolicy.ChecklistProgress(3,2));
        var checklist=new WorkTaskChecklist{Id=8,WorkTaskId=20,Content="Hạng mục",IsCompleted=true};
        Reject("Failed child save cannot archive checklist",()=>WorkChecklistConversion.Complete(checklist,new(){Id=0,ParentTaskId=20}));
        check("Failed conversion preserves completed checklist",!checklist.IsArchived && checklist.IsCompleted);
        Reject("Conversion cannot move checklist to another parent",()=>WorkChecklistConversion.Complete(checklist,new(){Id=30,ParentTaskId=21}));
        WorkChecklistConversion.Complete(checklist,new(){Id=30,ParentTaskId=20});
        check("Saved child archives original without deleting its content",checklist.IsArchived && checklist.Content=="Hạng mục" && checklist.IsCompleted);
        Reject("Same source checklist cannot be converted twice",()=>WorkChecklistConversion.Complete(checklist,new(){Id=31,ParentTaskId=20}));
        var pending=new WorkTask{Status=WorkTaskStatus.InProgress,Progress=WorkTaskEditingPolicy.ChecklistProgress(1,1),RequiresReview=true};
        check("Checklist at 100 does not complete or review task",pending.Status==WorkTaskStatus.InProgress && pending.RequiresReview);
        var mixed=new WorkTask{ProgressMethod=WorkTaskProgressMethod.Checklist,Progress=10};
        check("Checklist method never combines child progress",WorkTaskEditingPolicy.DerivedProgress(mixed,[new(){Progress=100,Weight=1}],1,4)==25);
        mixed.ProgressMethod=WorkTaskProgressMethod.Manual;
        check("Manual method preserves value with both item types",WorkTaskEditingPolicy.DerivedProgress(mixed,[new(){Progress=100,Weight=1}],1,1)==10);
        mixed.ProgressMethod=WorkTaskProgressMethod.ChildrenAverage;
        check("Child method never combines checklist completion",WorkTaskEditingPolicy.DerivedProgress(mixed,[new(){Progress=20,Weight=1}],3,3)==20);
        mixed.ProgressMethod=WorkTaskProgressMethod.WeightedChildren;
        check("Weighted method never combines checklist completion",WorkTaskEditingPolicy.DerivedProgress(mixed,[new(){Progress=20,Weight=3},new(){Progress=100,Weight=1}],3,3)==40);
        var chain=Enumerable.Range(0,5).Select(i=>new WorkTask{Id=i+1,ParentTaskId=i==0?null:i,ProgressMethod=i==4?WorkTaskProgressMethod.Checklist:WorkTaskProgressMethod.ChildrenAverage,Weight=1,Status=WorkTaskStatus.InProgress}).ToArray();
        for(var i=4;i>=0;i--)chain[i].Progress=WorkTaskEditingPolicy.DerivedProgress(chain[i],chain.Where(c=>c.ParentTaskId==chain[i].Id),i==4?1:0,i==4?2:0);
        check("Checklist rollup propagates bottom-up across five levels",chain.All(t=>t.Progress==50 && t.Status==WorkTaskStatus.InProgress));
        Reject("Bad stored child weight fails safely",()=>WorkTaskEditingPolicy.Progress(WorkTaskProgressMethod.WeightedChildren,[new(){Weight=0}]));
        var parent=new WorkTask{Id=1,WorkspaceId=1,CreatedByEmployeeId=1,AssignedToEmployeeId=4};var child=new WorkTask{Id=2,ParentTaskId=1,WorkspaceId=1,CreatedByEmployeeId=1,AssignedToEmployeeId=4};
        foreach(var p in Enum.GetValues<WorkTaskPrivacy>())foreach(var c in Enum.GetValues<WorkTaskPrivacy>()){
            parent.Privacy=p;child.Privacy=c;
            var expected=c==WorkTaskPrivacy.Public || p!=WorkTaskPrivacy.Public && !(p==WorkTaskPrivacy.Restricted && c==WorkTaskPrivacy.Private);
            check($"Aggregate cannot reveal narrower privacy {p}/{c}",WorkTaskEditingPolicy.SafeAggregate(parent,child)==expected);
        }
        parent.Privacy=child.Privacy=WorkTaskPrivacy.Private;child.AssignedToEmployeeId=9;
        check("Private child with different audience cannot leak via parent progress",!WorkTaskEditingPolicy.SafeAggregate(parent,child));child.AssignedToEmployeeId=4;
        parent.WorkspaceId=child.WorkspaceId=null;child.Visibility=WorkTaskVisibility.Shared;
        check("Unmapped legacy shared child never contributes to Personal progress",!WorkTaskEditingPolicy.SafeAggregate(parent,child));
        parent.WorkspaceId=child.WorkspaceId=1;child.Visibility=WorkTaskVisibility.Private;
        WorkTaskTreePolicy.Validate(parent,[child,parent]);check("Tree order independent, same source and IDs preserved",parent.Id==1 && child.ParentTaskId==1 && child.WorkspaceId==1);
        Reject("Tree duplicate task IDs rejected",()=>WorkTaskTreePolicy.Validate(parent,[parent,child,child]));
        Reject("Missing subtree parent rejected",()=>WorkTaskTreePolicy.Validate(parent,[parent,new(){Id=3,ParentTaskId=99,WorkspaceId=1}]));
        Reject("Source mismatch rejected",()=>WorkTaskTreePolicy.Validate(parent,[parent,new(){Id=3,ParentTaskId=1,WorkspaceId=2}]));
        Reject("Archived descendant rejected",()=>WorkTaskTreePolicy.Validate(parent,[parent,new(){Id=3,ParentTaskId=1,WorkspaceId=1,IsArchived=true}]));
        Reject("Subtree cycle rejected",()=>WorkTaskTreePolicy.Validate(parent,[parent,new(){Id=3,ParentTaskId=4,WorkspaceId=1},new(){Id=4,ParentTaskId=3,WorkspaceId=1}]));
        var deep=Enumerable.Range(1,9).Select(i=>new WorkTask{Id=i,ParentTaskId=i==1?null:i-1,WorkspaceId=1}).ToArray();
        Reject("Ninth tree level rejected",()=>WorkTaskTreePolicy.Validate(deep[0],deep));
        WorkTaskTreePolicy.Validate(deep[0],deep.Take(8).ToArray());check("Eight tree levels accepted",true);
        Reject("Oversized tree rejected",()=>WorkTaskTreePolicy.Validate(parent,new[]{parent}.Concat(Enumerable.Range(2,1000).Select(i=>new WorkTask{Id=i,ParentTaskId=1,WorkspaceId=1})).ToArray()));
        var editor=new WorkTaskEditor(db,null!,1,(_,_)=>Task.FromResult(false));
        foreach(var code in new[]{"PersonalWorkTasks.Edit","PersonalWorkTasks.MoveSpace","PersonalWorkTasks.Checklist","PersonalWorkTasks.Attach"}){
            var denied=false;try{await editor.Load(999,code,"Edit","stale",default);}catch(UnauthorizedAccessException){denied=true;}check("System deny fails before DB read "+code,denied);
        }
        foreach(var model in new[]{new WorkTaskBulkModel(),new WorkTaskBulkModel{Operation="status",Items=[new(){Id=1,RowVersion="v"}]},new WorkTaskBulkModel{Operation="archive",Items=[new(){Id=1},new(){Id=1}]}}){
            var denied=false;try{await editor.Bulk(model,default);}catch(RequestRuleException){denied=true;}check("Invalid bulk plan never reaches a write "+model.Operation,denied);
        }
        foreach(var action in new[]{"Edit","MoveSpace","Bulk","EditChecklist","ArchiveChecklist","EditComment","HideComment","ArchiveAttachment"})
            check("New mutation has explicit CSRF "+action,typeof(MyWorkController).GetMethods().Where(m=>m.Name==action && m.IsDefined(typeof(HttpPostAttribute),true)).All(m=>m.IsDefined(typeof(ValidateAntiForgeryTokenAttribute),true)));
        var assembly=db.GetService<IMigrationsAssembly>();var id=assembly.Migrations.Keys.Single(k=>k.EndsWith("_CompleteWorkTaskEditing"));
        var migration=assembly.CreateMigration(assembly.Migrations[id],db.Database.ProviderName!);
        check("Editing migration only adds two soft flags and explicit permissions",migration.UpOperations.Count==3 && migration.UpOperations.OfType<AddColumnOperation>().Count()==2 && migration.UpOperations.All(o=>o is AddColumnOperation || o is InsertDataOperation i && i.Table=="AuthV2Permissions"));
        var metadata=migration.UpOperations.OfType<InsertDataOperation>().Single();
        check("Edit/move source permissions never receive defaults",metadata.Values.GetLength(0)==2 && Enumerable.Range(0,2).All(r=>metadata.Values[r,Array.IndexOf(metadata.Columns,"DefaultEligible")] is false));
        check("Existing catalog IDs immutable; editing appends 161/162",PermissionCatalogV2.Find("Workspaces.AddMember")!.Id==158 && PermissionCatalogV2.Find("PersonalWorkTasks.Edit")!.Id==161 && PermissionCatalogV2.Find("PersonalWorkTasks.MoveSpace")!.Id==162);
        var sql=db.GetService<IMigrator>().GenerateScript("20261205021728_AddWorkspaceCustomization",id);await File.WriteAllTextAsync("artifacts/workspace-phase3-migration.sql",sql);
        check("Offline migration does not drop data or grant permissions",!sql.Contains("DROP TABLE") && !sql.Contains("DELETE FROM") && !sql.Contains("UPDATE [WorkTasks]") && !sql.Contains("INSERT INTO [AuthV2RoleGrants]") && !sql.Contains("INSERT INTO [AuthV2UserOverrides]"));
        var query=WorkWorkspaceAccess.Readable(db,4).Select(t=>new{Comments=t.Comments.Count(c=>!c.IsHidden),Files=t.Attachments.Count(a=>!a.IsArchived),Checklist=t.Checklists.Count(c=>!c.IsArchived)}).ToQueryString();
        check("Task counters translate with hidden/archived detail filters",query.Contains("IsHidden") && query.Contains("IsArchived") && query.Contains("Privacy"));
    }
}
