using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Services;

namespace NhatTanHRM.Controllers;

public sealed partial class MyWorkController
{
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SavePreference(string tab, string view, string? filterJson, string? columnsJson, int? workspaceId, string? rowVersion, CancellationToken ct)
    {
        var actor=await CurrentEmployeeId(ct);
        if(actor==null || UserId==null || !await HasPersonalPermission("PersonalWorkTasks.SavePreference",actor.Value,ct)) return Forbid();
        if(!ModelState.IsValid || tab is not ("all" or "assigned" or "created" or "collaborating" or "following" or "reviewing") || !WorkWorkspaceConfigurationPolicy.ValidView(view)) return BadRequest("Tùy chọn không hợp lệ.");
        var columns=WorkTablePreferences.Normalize(columnsJson); var filters=WorkTablePreferences.NormalizeFilters(filterJson);
        byte[] version;
        if(workspaceId.HasValue) {
            if(!await WorkWorkspaceAccess.Memberships(db,actor.Value).AnyAsync(w=>w.Id==workspaceId,ct)) return Forbid();
            var item=await db.WorkWorkspaceUserPreferences.SingleOrDefaultAsync(p=>p.UserId==UserId && p.WorkspaceId==workspaceId,ct);
            if(item==null) {
                if(!string.IsNullOrEmpty(rowVersion)) return Conflict("Tùy chọn đã thay đổi.");
                item=new(){UserId=UserId,WorkspaceId=workspaceId.Value};db.WorkWorkspaceUserPreferences.Add(item);
            } else if(rowVersion!=Convert.ToBase64String(item.RowVersion)) return Conflict("Tùy chọn đã thay đổi ở phiên khác. Hãy tải lại.");
            item.ViewMode=view;item.ColumnsJson=columns;item.FilterJson=filters;
            await db.SaveChangesAsync(ct);version=item.RowVersion;
        } else {
            var item=await db.WorkUserPreferences.SingleOrDefaultAsync(p=>p.UserId==UserId,ct);
            if(item==null) {
                if(!string.IsNullOrEmpty(rowVersion)) return Conflict("Tùy chọn đã thay đổi.");
                item=new(){UserId=UserId};db.WorkUserPreferences.Add(item);
            } else if(rowVersion!=Convert.ToBase64String(item.RowVersion)) return Conflict("Tùy chọn đã thay đổi ở phiên khác. Hãy tải lại.");
            item.ActiveTab=tab;item.ViewMode=view;item.ColumnsJson=columns;item.FilterJson=filters;
            await db.SaveChangesAsync(ct);version=item.RowVersion;
        }
        // Personal search terms/layouts are not written into a workspace-visible audit log.
        return Json(new{rowVersion=Convert.ToBase64String(version)});
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RestoreGroup(int id, string rowVersion, CancellationToken ct)
    {
        var actor=await CurrentEmployeeId(ct);
        if(actor==null || !await HasPersonalPermission("PersonalWorkGroups.Edit",actor.Value,ct)) return Forbid();
        var group=await db.WorkPersonalGroups.SingleOrDefaultAsync(g=>g.Id==id && g.EmployeeId==actor && g.IsArchived,ct);
        if(group==null)return NotFound();
        if(rowVersion!=Convert.ToBase64String(group.RowVersion))return Conflict("Nhóm đã thay đổi, hãy tải lại.");
        group.IsArchived=false;
        db.AuditLogs.Add(new(){EmployeeID=actor,UserID=UserId,EntityName="WorkPersonalGroup",EntityID=id.ToString(),Action="Restore",Description="Khôi phục nhóm công việc cá nhân.",OldValues="{\"IsArchived\":true}",NewValues="{\"IsArchived\":false}"});
        await db.SaveChangesAsync(ct);
        return RedirectToAction(nameof(Index));
    }
}
