using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;

namespace NhatTanHRM.Controllers;

public sealed partial class WorkspacesController
{
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Configure(WorkWorkspaceConfiguration model, CancellationToken ct, string? section = null)
    {
        if (!ModelState.IsValid) return BadRequest("Cấu hình không hợp lệ.");
        var w = await Load(model.Id, model.RowVersion, "PersonalWorkspaces.Configure", false, ct);
        var before = Snapshot(w);
        if (section is not (null or "permissions" or "workflow")) return BadRequest("Phần cấu hình không hợp lệ.");
        if (section != null) {
            var merged = WorkWorkspaceConfigurationPolicy.From(w.Settings);
            foreach (var property in typeof(WorkWorkspaceConfiguration).GetProperties().Where(p => p.PropertyType == typeof(bool)))
                if (property.Name.StartsWith("MembersCan", StringComparison.Ordinal) == (section == "permissions"))
                    property.SetValue(merged, property.GetValue(model));
            model = merged;
        }
        if (section != "permissions") {
            model.RequireCompletedChildren = true;
            model.RequireCancellationReason = true;
        }
        WorkWorkspaceConfigurationPolicy.Apply(model, w.Settings);
        await Save(w, "Configured", before, ct);
        return Ok();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MoveTask(int workspaceId, int taskId, int? groupId, string rowVersion, string taskVersion, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest();
        var actor = await Actor(ct);
        var w = await Load(workspaceId, rowVersion, "PersonalWorkspaces.MoveTask", false, ct);
        await Require("PersonalWorkTasks.View", ct); await Require("PersonalWorkTasks.SharedView", ct);
        if (groupId.HasValue && !await db.WorkGroups.AnyAsync(g=>g.Id==groupId && g.WorkspaceId==workspaceId && !g.IsArchived,ct)) return Forbid();
        var root = await WorkWorkspaceAccess.Writable(db,actor).SingleOrDefaultAsync(t=>t.Id==taskId && t.WorkspaceId==workspaceId,ct);
        if(root==null) return Forbid();
        if(taskVersion!=Convert.ToBase64String(root.RowVersion)) return Conflict("Công việc đã thay đổi. Hãy tải lại danh sách.");
        if(root.ParentTaskId.HasValue) return BadRequest("Chuyển công việc cha để giữ nguyên cấu trúc công việc con.");
        if(!WorkWorkspaceAccess.CanManage(w,actor) && !await db.WorkTasks.AnyAsync(t=>t.Id==taskId &&
            (t.CreatedByEmployeeId==actor || t.AssignedToEmployeeId==actor || t.Participants.Any(p=>p.EmployeeId==actor && p.Role==WorkTaskParticipantRole.Collaborator)),ct)) return Forbid();
        var tasks = new List<WorkTask>{root}; var seen = new HashSet<int>{root.Id}; var parents = new[]{root.Id};
        for(var depth=0;parents.Length>0;depth++) {
            if(depth>=8 || tasks.Count>1000) return BadRequest("Cây công việc vượt giới hạn chuyển nhóm.");
            var children=await db.WorkTasks.Where(t=>t.ParentTaskId.HasValue && parents.Contains(t.ParentTaskId.Value)).ToListAsync(ct);
            var readableIds=WorkWorkspaceAccess.Writable(db,actor).Select(t=>t.Id);
            var ids=children.Select(t=>t.Id).ToArray();
            if(children.Any(t=>t.WorkspaceId!=workspaceId || t.IsArchived) || await readableIds.CountAsync(id=>ids.Contains(id),ct)!=ids.Length)
                return BadRequest("Có công việc con không đủ quyền hoặc đã lưu trữ. Cần xử lý trước khi chuyển nhóm.");
            foreach(var child in children) if(!seen.Add(child.Id)) return BadRequest("Quan hệ công việc con không hợp lệ.");
            tasks.AddRange(children);parents=ids;
        }
        if(await db.WorkTaskOperationalRequests.AnyAsync(r=>seen.Contains(r.WorkTaskId) && r.Status==WorkOperationalStatus.Pending,ct))return BadRequest("Xử lý yêu cầu vận hành trước khi chuyển nhóm.");
        var before=Snapshot(w);
        foreach(var task in tasks) {
            var old=task.WorkGroupId; task.WorkGroupId=groupId; task.UpdatedAtUtc=DateTime.UtcNow;
            db.WorkTaskHistories.Add(new(){WorkTaskId=task.Id,ActorEmployeeId=actor,Action="GroupChanged",
                BeforeJson=System.Text.Json.JsonSerializer.Serialize(new{WorkGroupId=old}),AfterJson=System.Text.Json.JsonSerializer.Serialize(new{WorkGroupId=groupId})});
        }
        // Task-specific IDs/history stay behind each task ACL, including private tasks.
        await Save(w,"TasksMoved",before,ct,new{WorkGroupId=groupId});
        return Ok();
    }
}
