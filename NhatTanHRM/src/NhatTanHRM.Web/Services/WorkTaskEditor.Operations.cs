using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;

namespace NhatTanHRM.Services;

public sealed partial class WorkTaskEditor
{
    public async Task MoveSpace(int id,int? destinationId,int? groupId,string version,string sourceVersion,string destinationVersion,CancellationToken ct)
    {
        var root=await Load(id,"PersonalWorkTasks.MoveSpace","Edit",version,ct);await Require("PersonalWorkTasks.Edit",ct);
        if(root.ParentTaskId.HasValue || root.WorkspaceId==destinationId)throw new RequestRuleException("Chỉ chuyển cả cây công việc gốc sang một không gian khác.");
        var source=await Source(root.WorkspaceId,ct);var destination=await Source(destinationId,ct);
        if(source!=null && sourceVersion!=Convert.ToBase64String(source.RowVersion) || destinationId.HasValue &&
           (destination==null || destinationVersion!=Convert.ToBase64String(destination.RowVersion)))throw new DbUpdateConcurrencyException();
        if(destination!=null){
            await Require("PersonalWorkTasks.SharedView",ct);await Require("PersonalWorkTasks.SharedCreate",ct);
            if(!WorkWorkspaceConfigurationPolicy.Allows(destination,employee,"Create"))throw new UnauthorizedAccessException();
        }
        await Require("PersonalWorkTasks.Create",ct);
        if(groupId.HasValue && (destination==null || !await db.WorkGroups.AnyAsync(g=>g.Id==groupId && g.WorkspaceId==destinationId && !g.IsArchived,ct)))throw new UnauthorizedAccessException();
        var tree=await Tree(root,ct);
        await WorkTaskMetadataService.GuardMove(db,tree.Select(t=>t.Id).ToArray(),ct);
        foreach(var task in tree){
            await NoOpenRequests(task.Id,ct);
            if(!WorkTaskEditingPolicy.CanOrganize(task,employee,source) || !WorkTaskEditingPolicy.CanEdit(task,employee,source) ||
               destination==null && task.CreatedByEmployeeId!=employee)throw new UnauthorizedAccessException();
            if(task.WorkProjectId.HasValue)throw new RequestRuleException("Công việc dự án cũ cần phương án chuyển đổi riêng.");
            if(destination!=null && WorkTaskEditingPolicy.Related(task).Any(person=>!WorkWorkspaceAccess.IsMember(destination,person)))
                throw new RequestRuleException("Tất cả người liên quan trong cây phải là thành viên của không gian đích. Không tự loại bỏ hoặc thêm thành viên.");
            await ValidatePeople(task,destination,null,ct,true);
        }
        foreach(var task in tree){
            var before=WorkTaskEditingPolicy.Snapshot(task);var privacy=WorkWorkspaceConfigurationPolicy.EffectivePrivacy(task);
            task.WorkspaceId=destinationId;task.Workspace=destination;task.WorkGroupId=groupId;
            task.Privacy=destination==null?null:privacy;task.Visibility=destination!=null && privacy==WorkTaskPrivacy.Public?WorkTaskVisibility.Shared:WorkTaskVisibility.Private;
            task.UpdatedAtUtc=DateTime.UtcNow;History(task,"WorkspaceMoved",before,WorkTaskEditingPolicy.Snapshot(task));
        }
        foreach(var task in tree)await ValidateAggregation(task,ct);
        foreach(var space in new[]{source,destination}.Where(w=>w!=null)){space!.UpdatedAtUtc=DateTime.UtcNow;db.Entry(space).Property(w=>w.UpdatedAtUtc).IsModified=true;}
        await db.SaveChangesAsync(ct);
    }
    public async Task Bulk(WorkTaskBulkModel model,CancellationToken ct)
    {
        if(model.Items.Length is <1 or >100 || model.Items.Select(i=>i.Id).Distinct().Count()!=model.Items.Length ||
           model.Operation is not ("priority" or "archive" or "personalGroup") || model.Operation=="priority" &&
           (!model.Priority.HasValue || !Enum.IsDefined(model.Priority.Value)))throw new RequestRuleException("Danh sách hoặc thao tác hàng loạt không hợp lệ (tối đa 100 công việc).");
        if(model.Operation=="personalGroup"){
            await Require("PersonalWorkGroups.Edit",ct);
            if(model.PersonalGroupId.HasValue && !await db.WorkPersonalGroups.AnyAsync(g=>g.Id==model.PersonalGroupId && g.EmployeeId==employee && !g.IsArchived,ct))throw new UnauthorizedAccessException();
        }
        var tasks=new List<WorkTask>();var ids=model.Items.Select(i=>i.Id).ToArray();
        foreach(var item in model.Items){
            var code=model.Operation=="priority"?"PersonalWorkTasks.Edit":model.Operation=="archive"?"PersonalWorkTasks.Delete":"PersonalWorkGroups.Edit";
            var operation=model.Operation=="priority"?"Edit":model.Operation=="archive"?"Delete":"GroupMove";
            var task=await Load(item.Id,code,operation,item.RowVersion,ct,write:model.Operation!="personalGroup");
            if(model.Operation=="personalGroup" && item.RowVersion!=Convert.ToBase64String(task.RowVersion))throw new DbUpdateConcurrencyException();
            if(model.Operation=="archive" && (task.CreatedByEmployeeId!=employee || await db.WorkTasks.AnyAsync(c=>c.ParentTaskId==task.Id && !c.IsArchived && !ids.Contains(c.Id),ct)))
                throw new RequestRuleException("Chỉ người tạo được lưu trữ; cần chọn toàn bộ công việc con còn hoạt động hoặc xử lý trước.");
            if(model.Operation=="archive")await ArchiveGuard(task,ct,ids.ToHashSet());
            tasks.Add(task);
        }
        // Validation above completes before any tracked business row is changed.
        foreach(var task in tasks){
            if(model.Operation=="priority"){
                var before=task.Priority;task.Priority=model.Priority!.Value;task.UpdatedAtUtc=DateTime.UtcNow;History(task,"PriorityChanged",new{Priority=before},new{task.Priority});
            }else if(model.Operation=="archive"){
                task.IsArchived=true;task.UpdatedAtUtc=DateTime.UtcNow;History(task,"Archived",new{IsArchived=false},new{IsArchived=true});
            }else{
                var links=await db.WorkPersonalGroupTasks.Where(l=>l.WorkTaskId==task.Id && l.Group.EmployeeId==employee).ToListAsync(ct);
                db.WorkPersonalGroupTasks.RemoveRange(links.Where(l=>l.WorkPersonalGroupId!=model.PersonalGroupId));
                if(model.PersonalGroupId.HasValue && !links.Any(l=>l.WorkPersonalGroupId==model.PersonalGroupId))db.WorkPersonalGroupTasks.Add(new(){WorkTaskId=task.Id,WorkPersonalGroupId=model.PersonalGroupId.Value});
                // Personal organization is not exposed in a shared task history.
            }
        }
        await db.SaveChangesAsync(ct);
    }
}
