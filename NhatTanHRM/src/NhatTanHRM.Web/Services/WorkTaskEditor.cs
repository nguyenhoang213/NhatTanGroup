using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;

namespace NhatTanHRM.Services;

// Uses the existing request-scoped DbContext and workspace transaction/filter. Never starts a host or database.
public sealed partial class WorkTaskEditor(ApplicationDbContext db, PermissionService permissions, int employee,
    Func<string,CancellationToken,Task<bool>> allowed,string? actingUserId=null)
{
    private Task<bool> AssignmentAllowed(PermissionResource target,CancellationToken ct)=>actingUserId==null?
        permissions.AllowsAsync("WorkTasks.Assign",target,ct):permissions.AllowsAsync(actingUserId,"WorkTasks.Assign",target,ct);
    public PermissionService Permissions=>permissions;
    public async Task Require(string code,CancellationToken ct){if(!await allowed(code,ct))throw new UnauthorizedAccessException();}
    public async Task<WorkWorkspace?> Source(int? id,CancellationToken ct)=>id.HasValue ?
        await WorkWorkspaceAccess.Memberships(db,employee).Include(w=>w.Members).Include(w=>w.Settings).SingleOrDefaultAsync(w=>w.Id==id,ct) : null;
    public async Task<WorkTask> Load(int id,string code,string operation,string? version,CancellationToken ct,bool write=true)
    {
        await Require("PersonalWorkTasks.View",ct);await Require(code,ct);
        var task=await (write?WorkWorkspaceAccess.Writable(db,employee):WorkWorkspaceAccess.Readable(db,employee))
            .Include(t=>t.Participants).SingleOrDefaultAsync(t=>t.Id==id,ct) ?? throw new UnauthorizedAccessException();
        var source=await Source(task.WorkspaceId,ct);
        if(task.WorkspaceId.HasValue){
            await Require("PersonalWorkTasks.SharedView",ct);
            if(source==null || !WorkWorkspaceConfigurationPolicy.Allows(source,employee,operation))throw new UnauthorizedAccessException();
        }
        if(operation=="Edit" && !WorkTaskEditingPolicy.CanEdit(task,employee,source))throw new UnauthorizedAccessException();
        if(write && (string.IsNullOrEmpty(version) || version!=Convert.ToBase64String(task.RowVersion)))throw new DbUpdateConcurrencyException();
        return task;
    }
    public async Task ValidatePeople(WorkTask task,WorkWorkspace? source,WorkTask? before,CancellationToken ct,bool revalidate=false,bool assignmentAuthority=true)
    {
        var old=before==null || revalidate?[]:WorkTaskEditingPolicy.Related(before);
        var targets=WorkTaskEditingPolicy.Related(task).Where(id=>(revalidate || id!=task.CreatedByEmployeeId) && !old.Contains(id)).ToArray();
        // The creator is also a valid assignee/participant and must be checked when newly selected.
        if(!old.Contains(task.AssignedToEmployeeId))targets=targets.Append(task.AssignedToEmployeeId).Distinct().ToArray();
        foreach(var id in targets){
            var person=await db.Users.AsNoTracking().Where(u=>u.EmployeeID==id && u.isActive && u.Employee!=null && u.Employee.isActive &&
                (u.LockoutEnd==null || u.LockoutEnd<=DateTimeOffset.UtcNow)).Select(u=>new{u.Id,u.EmployeeID,u.Employee!.BranchID,u.Employee.DepartmentID}).SingleOrDefaultAsync(ct);
            if(person==null || source!=null && !WorkWorkspaceAccess.IsMember(source,id))throw new RequestRuleException("Người tham gia phải có tài khoản đang hoạt động và thuộc không gian đích.");
            foreach(var code in source==null?new[]{"PersonalWorkTasks.View"}:new[]{"PersonalWorkTasks.View","PersonalWorkTasks.SharedView"}){
                var scope=await permissions.GetScopeAsync(person.Id,code,ct);
                if(scope==null || !scope.Allows(id,person.BranchID,person.DepartmentID,id))throw new RequestRuleException("Người được chọn chưa có quyền truy cập module hoặc không gian chung.");
            }
            if(id!=employee && assignmentAuthority){
                if(source!=null && !WorkWorkspaceConfigurationPolicy.Allows(source,employee,"Assign") ||
                   !await AssignmentAllowed(new(id,person.BranchID,person.DepartmentID),ct))throw new UnauthorizedAccessException();
            }
        }
        if(assignmentAuthority && task.AssignedToEmployeeId==employee && (before==null || before.AssignedToEmployeeId!=employee) && source!=null &&
           !WorkWorkspaceConfigurationPolicy.Allows(source,employee,"SelfAssign"))throw new UnauthorizedAccessException();
    }
    public static void SetParticipants(WorkTask task,int[] collaborators,int[] followers)
    {
        var desired=collaborators.Select(id=>(Id:id,Role:WorkTaskParticipantRole.Collaborator))
            .Concat(followers.Select(id=>(Id:id,Role:WorkTaskParticipantRole.Follower))).ToArray();
        foreach(var old in task.Participants.Where(p=>p.Role!=WorkTaskParticipantRole.Reviewer && !desired.Contains((p.EmployeeId,p.Role))).ToArray())task.Participants.Remove(old);
        foreach(var item in desired.Where(i=>!task.Participants.Any(p=>p.EmployeeId==i.Id && p.Role==i.Role)))
            task.Participants.Add(new(){EmployeeId=item.Id,Role=item.Role});
    }
    public async Task<List<WorkTask>> Tree(WorkTask root,CancellationToken ct)
    {
        var descendantIds = WorkTaskTreeQuery.Descendants(db.WorkTasks, root.Id, 8);
        var children = await db.WorkTasks.Include(t => t.Participants).AsSplitQuery()
            .Where(t => descendantIds.Contains(t.Id)).OrderBy(t => t.Id).Take(1001).ToListAsync(ct);
        var ids = children.Select(t => t.Id).ToArray();
        if (children.Any(t => t.WorkspaceId != root.WorkspaceId || t.IsArchived) ||
            await WorkWorkspaceAccess.Writable(db, employee).CountAsync(t => ids.Contains(t.Id), ct) != ids.Length)
            throw new RequestRuleException("Có công việc con khác nguồn, đã lưu trữ hoặc không đủ quyền. Chưa thể chuyển cả cây.");
        var result = WorkTaskTreePolicy.BreadthFirst(root, new[] { root }.Concat(children).ToArray(), 1000);
        WorkTaskTreePolicy.Validate(root,result);
        return result;
    }
    public void History(WorkTask task,string action,object? before,object? after)=>db.WorkTaskHistories.Add(new(){Task=task,ActorEmployeeId=employee,
        Action=action,BeforeJson=before==null?null:JsonSerializer.Serialize(before),AfterJson=after==null?null:JsonSerializer.Serialize(after)});
    public async Task ValidateAggregation(WorkTask task,CancellationToken ct)
    {
        if(task.ProgressMethod is WorkTaskProgressMethod.ChildrenAverage or WorkTaskProgressMethod.WeightedChildren){
            var children=await db.WorkTasks.Include(t=>t.Participants).Where(t=>t.ParentTaskId==task.Id && !t.IsArchived).ToListAsync(ct);
            if(children.Any(c=>!WorkTaskEditingPolicy.SafeAggregate(task,c)))throw new RequestRuleException("Không thể tổng hợp tiến độ từ công việc con có phạm vi riêng tư hẹp hơn công việc cha.");
        }
        if(task.ParentTaskId is int parentId){
            var parent=await db.WorkTasks.Include(t=>t.Participants).SingleAsync(t=>t.Id==parentId,ct);
            if(parent.ProgressMethod is WorkTaskProgressMethod.ChildrenAverage or WorkTaskProgressMethod.WeightedChildren && !WorkTaskEditingPolicy.SafeAggregate(parent,task))
                throw new RequestRuleException("Phạm vi người xem phải tương thích với cách tổng hợp tiến độ của công việc cha.");
        }
    }
    public async Task Edit(WorkTaskEditModel model,CancellationToken ct)
    {
        var task=await Load(model.Id,"PersonalWorkTasks.Edit","Edit",model.RowVersion,ct);
        var source=await Source(task.WorkspaceId,ct);
        if(source!=null && model.WorkspaceVersion!=Convert.ToBase64String(source.RowVersion))throw new DbUpdateConcurrencyException();
        if(source!=null)model.Privacy??=WorkWorkspaceConfigurationPolicy.EffectivePrivacy(task);
        model.ReviewerEmployeeId=model.RequiresReview?model.ReviewerEmployeeId??employee:task.RequiresReview?null:task.ReviewerEmployeeId;
        WorkTaskEditingPolicy.ValidateChanges(task,model,await db.WorkTaskReviews.AnyAsync(r=>r.WorkTaskId==task.Id,ct));
        await EditWorkflowGuard(task,model,ct);
        var previousAssignee=task.AssignedToEmployeeId;
        var before=WorkTaskEditingPolicy.Snapshot(task);
        var oldPeople=new WorkTask{CreatedByEmployeeId=task.CreatedByEmployeeId,AssignedToEmployeeId=task.AssignedToEmployeeId,ReviewerEmployeeId=task.ReviewerEmployeeId,
            Participants=task.Participants.Select(p=>new WorkTaskParticipant{EmployeeId=p.EmployeeId,Role=p.Role}).ToList()};
        var roleChanges=!task.Participants.Where(p=>p.Role==WorkTaskParticipantRole.Collaborator).Select(p=>p.EmployeeId).Order().SequenceEqual(model.Collaborators.Order()) ||
            !task.Participants.Where(p=>p.Role==WorkTaskParticipantRole.Follower).Select(p=>p.EmployeeId).Order().SequenceEqual(model.Followers.Order());
        var organize=task.AssignedToEmployeeId!=model.AssignedToEmployeeId || roleChanges || task.RequiresReview!=model.RequiresReview || task.ReviewerEmployeeId!=model.ReviewerEmployeeId ||
            model.Privacy.HasValue && model.Privacy!=WorkWorkspaceConfigurationPolicy.EffectivePrivacy(task) || task.WorkGroupId!=model.WorkGroupId;
        if(organize && !WorkTaskEditingPolicy.CanOrganize(task,employee,source))throw new UnauthorizedAccessException();
        List<WorkTask> tree=[task];
        if(task.WorkGroupId!=model.WorkGroupId){
            if(task.ParentTaskId.HasValue || source==null)throw new RequestRuleException("Chỉ chuyển nhóm gốc của cả cây; phân nhóm cá nhân dùng thao tác riêng.");
            await Require("PersonalWorkspaces.MoveTask",ct);
            if(!WorkWorkspaceConfigurationPolicy.Allows(source,employee,"MoveTask"))throw new UnauthorizedAccessException();
            if(model.WorkGroupId.HasValue && !await db.WorkGroups.AnyAsync(g=>g.Id==model.WorkGroupId && g.WorkspaceId==source.Id && !g.IsArchived,ct))throw new UnauthorizedAccessException();
            tree=await Tree(task,ct);
            var movingIds=tree.Select(t=>t.Id).ToArray();
            if(await db.WorkTaskOperationalRequests.AnyAsync(r=>movingIds.Contains(r.WorkTaskId) && r.Status==WorkOperationalStatus.Pending,ct))throw new RequestRuleException("Xử lý các yêu cầu đang chờ trong cây trước khi chuyển nhóm.");
        }
        task.Title=model.Title.Trim();task.Description=model.Description?.Trim();task.StartAt=model.StartAt;task.DueAt=model.DueAt;task.Priority=model.Priority;
        task.AssignedToEmployeeId=model.AssignedToEmployeeId;task.ReviewerEmployeeId=model.ReviewerEmployeeId;task.RequiresReview=model.RequiresReview;
        task.ProgressMethod=model.ProgressMethod;task.Weight=model.Weight;
        if(source!=null){task.Privacy=WorkWorkspaceConfigurationPolicy.ForNewTask(source.Settings,model.Privacy,false);task.Visibility=task.Privacy==WorkTaskPrivacy.Public?WorkTaskVisibility.Shared:WorkTaskVisibility.Private;}
        SetParticipants(task,model.Collaborators,model.Followers);
        await ValidatePeople(task,source,oldPeople,ct,roleChanges);
        await ValidateAggregation(task,ct);
        if(task.RequiresReview)await ValidateReviewer(task,ct);
        if(previousAssignee!=task.AssignedToEmployeeId)task.AcceptanceState=WorkTaskWorkflowPolicy.Rules(task).Acceptance?WorkAcceptanceState.Pending:WorkAcceptanceState.NotRequired;
        if(oldPeople.AssignedToEmployeeId!=task.AssignedToEmployeeId){
            var person=await db.Employees.Where(e=>e.EmployeeID==task.AssignedToEmployeeId).Select(e=>new{e.BranchID,e.DepartmentID}).SingleAsync(ct);task.BranchId=person.BranchID;task.DepartmentId=person.DepartmentID;
            var userId=await db.Users.Where(u=>u.EmployeeID==task.AssignedToEmployeeId && u.isActive).Select(u=>u.Id).SingleAsync(ct);
            db.Notifications.Add(new(){UserId=userId,Category=NotificationCategory.Work,Target=NotificationTarget.WorkTask,ReferenceId=task.Id,
                EventKey=$"WorkTask.Assigned:{task.Id}:{task.AssignedToEmployeeId}:{Convert.ToHexString(task.RowVersion)}",Title="Bạn được giao công việc",Message=task.Title,SentAtUtc=DateTime.UtcNow,PushEligible=true});
        }
        foreach(var item in tree){
            if(item.WorkGroupId!=model.WorkGroupId){History(item,"GroupChanged",new{item.WorkGroupId},new{WorkGroupId=model.WorkGroupId});item.WorkGroupId=model.WorkGroupId;}
            item.UpdatedAtUtc=DateTime.UtcNow;
        }
        if(source!=null && tree.Count>1 || source!=null && organize){source!.UpdatedAtUtc=DateTime.UtcNow;db.Entry(source).Property(w=>w.UpdatedAtUtc).IsModified=true;}
        History(task,"Edited",before,WorkTaskEditingPolicy.Snapshot(task));
        await db.SaveChangesAsync(ct);
    }
}
