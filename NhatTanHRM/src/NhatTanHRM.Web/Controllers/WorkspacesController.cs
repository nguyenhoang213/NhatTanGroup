using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;

namespace NhatTanHRM.Controllers;

[Authorize]
[TypeFilter(typeof(WorkWorkspaceMutationFilter), Order = int.MinValue)]
public sealed partial class WorkspacesController(ApplicationDbContext db, PermissionService permissions) : Controller
{
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
    private async Task<int> Actor(CancellationToken ct) => await PersonalSpaceAccess.EmployeeIdAsync(db, User, ct)
        ?? throw new UnauthorizedAccessException();
    private async Task Require(string code, CancellationToken ct) {
        if (!await permissions.AllowsAsync(code, ct: ct)) throw new UnauthorizedAccessException();
    }
    private async Task<WorkWorkspace> Load(int id, string? version, string? code, bool owner, CancellationToken ct, bool allowInvitation = false)
    {
        var actor = await Actor(ct);
        if (code != null) await Require(code, ct);
        var w = await db.WorkWorkspaces.Include(x => x.Members).Include(x => x.Settings).SingleOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new RequestRuleException("Không tìm thấy không gian.");
        if (!WorkWorkspaceAccess.IsMember(w, actor) || code != null &&
            (owner ? w.OwnerEmployeeId != actor : code is "PersonalWorkspaces.CreateGroup" or "PersonalWorkspaces.EditGroup" or "PersonalWorkspaces.MoveTask" ? !WorkWorkspaceConfigurationPolicy.Allows(w,actor,code.Split('.')[1]) : !(WorkWorkspaceAccess.CanManage(w, actor) || allowInvitation && code == "PersonalWorkspaces.ManageMembers" && w.Settings.MembersCanInviteMembers && WorkWorkspaceAccess.IsMember(w, actor)))) throw new UnauthorizedAccessException();
        if (code != null && string.IsNullOrWhiteSpace(version) || version != null && version != Convert.ToBase64String(w.RowVersion)) throw new DbUpdateConcurrencyException();
        if (code != null && w.IsArchived && code != "PersonalWorkspaces.Restore") throw new RequestRuleException("Không gian đã lưu trữ, chỉ có thể khôi phục.");
        return w;
    }
    private async Task ActiveTarget(int employee, CancellationToken ct)
    {
        if (!await db.Users.AnyAsync(u => u.EmployeeID == employee && u.isActive && (u.LockoutEnd == null || u.LockoutEnd <= DateTimeOffset.UtcNow) && u.Employee != null && u.Employee.isActive, ct))
            throw new RequestRuleException("Nhân viên cần có tài khoản đang hoạt động.");
        var e = await db.Employees.Where(e => e.EmployeeID == employee).Select(e => new { e.BranchID, e.DepartmentID }).SingleAsync(ct);
        if (!await permissions.AllowsAsync("Workspaces.AddMember", new(employee, e.BranchID, e.DepartmentID), ct)) throw new UnauthorizedAccessException();
    }
    private async Task Save(WorkWorkspace w, string action, object? before, CancellationToken ct, object? details = null)
    {
        w.UpdatedAtUtc = DateTime.UtcNow;
        // Always advance the aggregate version, even when only a member row changes.
        if (w.Id != 0) db.Entry(w).Property(x => x.UpdatedAtUtc).IsModified = true;
        db.WorkWorkspaceHistories.Add(new() { Workspace = w, ActorUserId = UserId, ActorEmployeeId = await Actor(ct), Action = action,
            BeforeJson = before == null ? null : JsonSerializer.Serialize(before), AfterJson = JsonSerializer.Serialize(new { w.Name, w.Description, w.Color, w.Icon, w.OwnerEmployeeId, w.IsArchived, w.DefaultView,
                Configuration=WorkWorkspaceConfigurationPolicy.Snapshot(w.Settings), Details=details, Members = w.Members.Select(m => new { m.EmployeeId, m.Role, m.IsActive }) }) });
        await db.SaveChangesAsync(ct);
        if (Request.Headers["X-Workspace-Settings"] == "1")
            Response.Headers["X-Workspace-Version"] = Convert.ToBase64String(w.RowVersion);
    }
    private static object Snapshot(WorkWorkspace w) => new { w.Name, w.Description, w.Color, w.Icon, w.OwnerEmployeeId, w.IsArchived, w.DefaultView,
        Configuration=WorkWorkspaceConfigurationPolicy.Snapshot(w.Settings), Members = w.Members.Select(m => new { m.EmployeeId, m.Role, m.IsActive }).ToArray() };

    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken ct) { ViewBag.OwnerEmployeeId=await Actor(ct); await Require("PersonalWorkspaces.Create", ct); return PartialView("Create", new WorkWorkspaceForm()); }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(WorkWorkspaceForm model, CancellationToken ct)
    {
        var actor = await Actor(ct); await Require("PersonalWorkspaces.Create", ct);
        if (model.RequestId == Guid.Empty) return BadRequest("Thiếu mã yêu cầu tạo không gian.");
        var previous = await db.WorkWorkspaces.Include(w => w.Members).SingleOrDefaultAsync(w => w.CreatedByEmployeeId == actor && w.CreationKey == model.RequestId, ct);
        if (previous != null) return WorkWorkspaceAccess.IsMember(previous, actor) ? Json(new { id = previous.Id }) : Forbid();
        if (!ModelState.IsValid || model.Id != 0 || model.Managers.Length + model.Members.Length > 300) return BadRequest("Thông tin không gian không hợp lệ.");
        var all = model.Managers.Concat(model.Members).ToArray();
        if (all.Contains(actor) || all.Distinct().Count() != all.Length) return BadRequest("Danh sách nhân viên bị trùng hoặc đã có chủ sở hữu.");
        if (all.Length > 0) await Require("PersonalWorkspaces.ManageMembers", ct);
        if (model.Managers.Length > 0) await Require("PersonalWorkspaces.ManageRoles", ct);
        var w = new WorkWorkspace { Name = model.Name.Trim(), Description = model.Description?.Trim(), Color = model.Color, Icon = model.Icon,
            OwnerEmployeeId = actor, CreatedByEmployeeId = actor, CreationKey = model.RequestId, DefaultView=model.DefaultView, Settings = new() { MembersCanViewAllTasks = model.MembersCanViewAllTasks, MembersCanInviteMembers = model.MembersCanInviteMembers, MembersCanCreateTasks = model.MembersCanCreateTasks, MembersCanAssignTasks = model.MembersCanAssignTasks } };
        foreach (var id in all) { await ActiveTarget(id, ct); w.Members.Add(new() { EmployeeId = id, Role = model.Managers.Contains(id) ? WorkWorkspaceRole.Manager : WorkWorkspaceRole.Member }); }
        if (w.Name.Length == 0) return BadRequest("Nhập tên không gian.");
        db.WorkWorkspaces.Add(w); await Save(w, "Created", null, ct);
        return Json(new { id = w.Id });
    }

    [HttpGet]
    public async Task<IActionResult> Settings(int id, CancellationToken ct)
    {
        await Require("PersonalWorkTasks.View", ct);
        var actor = await Actor(ct); var w = await Load(id, null, null, false, ct);
        var canRead=await permissions.AllowsAsync("PersonalWorkTasks.View",ct:ct) && await permissions.AllowsAsync("PersonalWorkTasks.SharedView",ct:ct);
        var visible=WorkWorkspaceAccess.Readable(db,actor).Where(t=>canRead && t.WorkspaceId==id);
        var reportScope=await permissions.GetScopeAsync(UserId,"WorkReports.View",ct);
        var canStatistics=reportScope!=null && WorkWorkspaceConfigurationPolicy.Allows(w,actor,"Report");
        var statistics=visible.Where(t=>canStatistics);
        if(reportScope!=null && !reportScope.Company){
            if(reportScope.BranchIds.Count>0)statistics=statistics.Where(t=>t.BranchId.HasValue && reportScope.BranchIds.Contains(t.BranchId.Value));
            else if(reportScope.DepartmentIds.Count>0)statistics=statistics.Where(t=>t.DepartmentId.HasValue && reportScope.DepartmentIds.Contains(t.DepartmentId.Value));
            else statistics=statistics.Where(t=>t.AssignedToEmployeeId==actor);
        }
        var configuration=WorkWorkspaceConfigurationPolicy.From(w.Settings); configuration.Id=id;configuration.RowVersion=Convert.ToBase64String(w.RowVersion);
        var ids = w.Members.Where(m => m.IsActive).Select(m => m.EmployeeId).Append(w.OwnerEmployeeId).Distinct().ToArray();
        var people = await db.Employees.AsNoTracking().Where(e => ids.Contains(e.EmployeeID)).Select(e => new { e.EmployeeID, e.LastName, e.FirstName, e.EmployeeCode,
            Active = e.isActive && db.Users.Any(u => u.EmployeeID == e.EmployeeID && u.isActive && (u.LockoutEnd == null || u.LockoutEnd <= DateTimeOffset.UtcNow)),
            Assigned=statistics.Count(t=>t.AssignedToEmployeeId==e.EmployeeID),
            Completed=statistics.Count(t=>t.AssignedToEmployeeId==e.EmployeeID && t.Status==WorkTaskStatus.Completed),
            Reviewing=statistics.Count(t=>t.Status==WorkTaskStatus.PendingReview && (t.ReviewerEmployeeId==e.EmployeeID || t.Participants.Any(p=>p.EmployeeId==e.EmployeeID && p.Role==WorkTaskParticipantRole.Reviewer))) }).ToListAsync(ct);
        var grants = new HashSet<string>();
        foreach (var op in new[] { "Edit", "ManageMembers", "ManageRoles", "TransferOwnership", "Archive", "Restore", "Configure", "CreateGroup", "EditGroup", "MoveTask" })
            if (await permissions.AllowsAsync("PersonalWorkspaces." + op, ct: ct)) grants.Add(op);
        return PartialView(new WorkWorkspaceDetails { Form = new() { Id = w.Id, Name = w.Name, Description = w.Description, Color = w.Color, Icon = w.Icon,
                RowVersion = Convert.ToBase64String(w.RowVersion), MembersCanCreateTasks = w.Settings.MembersCanCreateTasks, MembersCanAssignTasks = w.Settings.MembersCanAssignTasks, DefaultView=w.DefaultView },
            People = people.Select(e => new WorkWorkspacePerson(e.EmployeeID, e.LastName + " " + e.FirstName, e.EmployeeCode, WorkWorkspaceAccess.Role(w, e.EmployeeID)!.Value, e.Active, e.Assigned, e.Completed, e.Reviewing)).ToList(),
            History = WorkWorkspaceAccess.CanManage(w, actor) ? await db.WorkWorkspaceHistories.AsNoTracking().Where(h => h.WorkspaceId == id).OrderByDescending(h => h.Id).Take(50)
                .Select(h => new WorkWorkspaceHistoryItem(h.CreatedAtUtc, db.Employees.Where(e => e.EmployeeID == h.ActorEmployeeId).Select(e => e.LastName + " " + e.FirstName).FirstOrDefault() ?? "Nhân viên", h.Action, h.BeforeJson, h.AfterJson)).ToListAsync(ct) : [],
            Role = WorkWorkspaceAccess.Role(w, actor), IsArchived = w.IsArchived, Permissions = grants, CreatedAtUtc=w.CreatedAtUtc, Configuration=configuration,
            Groups=await WorkWorkspaceQueries.Groups(db,id,actor,canRead).ToListAsync(ct), CanViewMemberStatistics=canStatistics });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(WorkWorkspaceForm model, CancellationToken ct)
    {
        if (!ModelState.IsValid || string.IsNullOrWhiteSpace(model.Name)) return BadRequest("Thông tin không hợp lệ.");
        var w = await Load(model.Id, model.RowVersion, "PersonalWorkspaces.Edit", false, ct); var before = Snapshot(w);
        w.Name = model.Name.Trim(); w.Description = model.Description?.Trim(); w.Color = model.Color; w.Icon = model.Icon; w.DefaultView=model.DefaultView;
        await Save(w, "Edited", before, ct); return Ok();
    }

    [HttpGet]
    public async Task<IActionResult> SearchEmployees(string? q, CancellationToken ct)
    {
        await Actor(ct); await Require("Workspaces.AddMember", ct);
        var scope = await permissions.GetScopeAsync(UserId, "Workspaces.AddMember", ct);
        var query = db.Employees.AsNoTracking().Where(e => e.isActive && db.Users.Any(u => u.EmployeeID == e.EmployeeID && u.isActive && (u.LockoutEnd == null || u.LockoutEnd <= DateTimeOffset.UtcNow)));
        if (scope?.V2Scope is not { } allowed) return Forbid();
        query = query.Where(allowed.Predicate<Employee>(e => e.EmployeeID, e => e.BranchID, e => e.DepartmentID));
        if (!string.IsNullOrWhiteSpace(q)) { var term = q.Trim(); query = query.Where(e => e.EmployeeCode.Contains(term) || (e.LastName + " " + e.FirstName).Contains(term) || e.Branch != null && e.Branch.BranchName.Contains(term) || e.Department != null && e.Department.DepartmentName.Contains(term)); }
        return Json(await query.OrderBy(e => e.EmployeeCode).Take(50).Select(e => new { id = e.EmployeeID, name = e.LastName + " " + e.FirstName, code = e.EmployeeCode, branch = e.Branch == null ? null : e.Branch.BranchName, department = e.Department == null ? null : e.Department.DepartmentName }).ToListAsync(ct));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AddMembers(int id, int[] employeeIds, string rowVersion, CancellationToken ct)
    {
        if (employeeIds.Length is 0 or > 300 || employeeIds.Distinct().Count() != employeeIds.Length) return BadRequest("Danh sách thành viên không hợp lệ.");
        var w = await Load(id, rowVersion, "PersonalWorkspaces.ManageMembers", false, ct, allowInvitation: true); var before = Snapshot(w);
        foreach (var target in employeeIds) {
            await ActiveTarget(target, ct);
            if (WorkWorkspaceAccess.IsMember(w, target)) return BadRequest("Nhân viên đã tham gia không gian.");
            var old = w.Members.SingleOrDefault(m => m.EmployeeId == target);
            if (old == null) w.Members.Add(new() { EmployeeId = target });
            else { old.Role = WorkWorkspaceRole.Member; old.IsActive = true; old.RemovedAtUtc = null; old.AddedAtUtc = DateTime.UtcNow; }
        }
        await Save(w, "MembersAdded", before, ct); return Ok();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveMember(int id, int employeeId, string rowVersion, CancellationToken ct)
    {
        var w = await Load(id, rowVersion, "PersonalWorkspaces.ManageMembers", false, ct);
        if (!WorkWorkspaceAccess.CanRemove(w, await Actor(ct), employeeId)) return Forbid();
        if (await WorkWorkspaceAccess.HasResponsibilityAsync(db, id, employeeId, ct)) {
            var actor = await Actor(ct);
            var visible = await WorkWorkspaceAccess.Readable(db, actor).Where(t => t.WorkspaceId == id && t.Status != WorkTaskStatus.Completed && t.Status != WorkTaskStatus.Cancelled &&
                (t.AssignedToEmployeeId == employeeId || t.ReviewerEmployeeId == employeeId || t.Participants.Any(p => p.EmployeeId == employeeId && p.Role == WorkTaskParticipantRole.Reviewer)))
                .Select(t => new { t.Id, t.Code, t.Title }).Take(100).ToArrayAsync(ct);
            return Conflict(new { message = "Cần chuyển giao trách nhiệm phụ trách/nghiệm thu trước khi loại thành viên. Công việc riêng tư không có quyền xem sẽ không được liệt kê.", tasks = visible });
        }
        var before = Snapshot(w); var member = w.Members.SingleOrDefault(m => m.EmployeeId == employeeId && m.IsActive);
        if (member == null) return NotFound(); member.IsActive = false; member.RemovedAtUtc = DateTime.UtcNow;
        await Save(w, "MemberRemoved", before, ct); return Ok();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangeRole(int id, int employeeId, WorkWorkspaceRole role, string rowVersion, CancellationToken ct)
    {
        var w = await Load(id, rowVersion, "PersonalWorkspaces.ManageRoles", true, ct);
        if (employeeId == w.OwnerEmployeeId || role is not (WorkWorkspaceRole.Manager or WorkWorkspaceRole.Member)) return BadRequest("Vai trò không hợp lệ.");
        await ActiveTarget(employeeId, ct);
        var member = w.Members.SingleOrDefault(m => m.EmployeeId == employeeId && m.IsActive); if (member == null) return NotFound();
        var before = Snapshot(w); member.Role = role; await Save(w, "RoleChanged", before, ct); return Ok();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> TransferOwnership(int id, int employeeId, string rowVersion, CancellationToken ct)
    {
        var w = await Load(id, rowVersion, "PersonalWorkspaces.TransferOwnership", true, ct);
        if (employeeId == w.OwnerEmployeeId || !WorkWorkspaceAccess.IsMember(w, employeeId)) return BadRequest("Chọn một thành viên khác đang tham gia.");
        await ActiveTarget(employeeId, ct); var before = Snapshot(w);
        WorkWorkspaceAccess.TransferOwner(w, await Actor(ct), employeeId);
        await Save(w, "OwnershipTransferred", before, ct); return Ok();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Archive(int id, string rowVersion, CancellationToken ct) {
        var w = await Load(id, rowVersion, "PersonalWorkspaces.Archive", true, ct); var before = Snapshot(w); w.IsArchived = true;
        await Save(w, "Archived", before, ct); return Ok();
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Restore(int id, string rowVersion, CancellationToken ct) {
        var w = await Load(id, rowVersion, "PersonalWorkspaces.Restore", true, ct); if (!w.IsArchived) return BadRequest(); var before = Snapshot(w); w.IsArchived = false;
        await Save(w, "Restored", before, ct); return Ok();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveTabs(WorkWorkspaceTabOrder[] items, CancellationToken ct)
    {
        var actor = await Actor(ct); await Require("PersonalWorkTasks.SavePreference", ct);
        if (!ModelState.IsValid || items.Length > 1000 || items.Select(i => i.WorkspaceId).Distinct().Count() != items.Length || items.Any(i => i.SortOrder is < 0 or > 10000)) return BadRequest();
        var ids = items.Select(i => i.WorkspaceId).ToArray();
        if (await WorkWorkspaceAccess.Memberships(db, actor).CountAsync(w => ids.Contains(w.Id), ct) != ids.Length) return Forbid();
        var preferences = await db.WorkWorkspaceUserPreferences.Where(p => p.UserId == UserId && ids.Contains(p.WorkspaceId)).ToDictionaryAsync(p => p.WorkspaceId, ct);
        foreach (var item in items) {
            var pref = preferences.GetValueOrDefault(item.WorkspaceId);
            if (pref == null) { if (item.RowVersion.Length != 0) return Conflict("Tab đã thay đổi."); pref = new() { UserId = UserId, WorkspaceId = item.WorkspaceId, SortOrder = item.SortOrder, IsPinned = item.IsPinned }; db.WorkWorkspaceUserPreferences.Add(pref); preferences.Add(item.WorkspaceId, pref); }
            else { if (item.RowVersion != Convert.ToBase64String(pref.RowVersion)) return Conflict("Thứ tự tab đã thay đổi, hãy tải lại."); pref.SortOrder = item.SortOrder; pref.IsPinned = item.IsPinned; }
        }
        await db.SaveChangesAsync(ct);
        return Ok(new { tabs = preferences.Values.Select(p => new { workspaceId = p.WorkspaceId, rowVersion = Convert.ToBase64String(p.RowVersion), p.IsPinned, p.SortOrder }) });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveGroup(int workspaceId, int? id, string name, string color, string rowVersion, bool archive, int sortOrder, bool isCollapsed, CancellationToken ct)
    {
        if (!ModelState.IsValid || sortOrder is < 0 or > 100000 || string.IsNullOrWhiteSpace(name) || name.Length > 120 || !System.Text.RegularExpressions.Regex.IsMatch(color ?? "", "^#[a-fA-F0-9]{6}$")) return BadRequest("Thông tin nhóm không hợp lệ.");
        var w = await Load(workspaceId, rowVersion, id.HasValue ? "PersonalWorkspaces.EditGroup" : "PersonalWorkspaces.CreateGroup", false, ct);
        var before = Snapshot(w);
        var group = id.HasValue ? await db.WorkGroups.SingleOrDefaultAsync(g => g.Id == id && g.WorkspaceId == workspaceId, ct) : null;
        if (id.HasValue && group == null) return NotFound();
        if (group == null) { group = new() { WorkspaceId = workspaceId, CreatedByEmployeeId = await Actor(ct) }; db.WorkGroups.Add(group); }
        if (await db.WorkGroups.AnyAsync(g => g.WorkspaceId == workspaceId && g.Id != (id ?? 0) && g.Name == name.Trim(), ct))
            return BadRequest("Tên nhóm đã tồn tại trong không gian này.");
        var groupBefore=id.HasValue ? new {group.Name,group.Color,group.IsArchived,group.SortOrder,group.IsCollapsed} : null;
        if(!id.HasValue) sortOrder=(await db.WorkGroups.Where(g=>g.WorkspaceId==workspaceId).Select(g=>(int?)g.SortOrder).MaxAsync(ct)??-1)+1;
        group.Name = name.Trim(); group.Color = color!; group.IsArchived = archive;group.SortOrder=sortOrder;group.IsCollapsed=isCollapsed;
        await Save(w, "GroupChanged", new { Workspace = before, GroupId = id, Group=groupBefore }, ct, new {Group=new {group.Name,group.Color,group.IsArchived,group.SortOrder,group.IsCollapsed}});
        return RedirectToAction("Index", "MyWork", new { space = "shared", workspaceId });
    }
}
