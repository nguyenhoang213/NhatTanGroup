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
public sealed class SystemWorkController(ApplicationDbContext db, PermissionService permissions, IWebHostEnvironment environment) : Controller
{
    private string? UserId => User.FindFirstValue(ClaimTypes.NameIdentifier);
    private bool exportList;

    [HttpGet]
    public async Task<IActionResult> Index(int? workspaceId, string? keyword, WorkTaskStatus? status, WorkTaskPriority? priority,
        string view = "list", int page = 1, int pageSize = 25, bool archivedSpaces = false, DateOnly? date = null, string calendarMode = "month", string tab = "all", int? workGroupId = null, CancellationToken ct = default)
    {
        if (!await SystemWorkAccess.IsAdmin(db, UserId, ct)) return Forbid();
        if (!ModelState.IsValid || !WorkWorkspaceConfigurationPolicy.ValidView(view) || tab is not ("all" or "assigned" or "created" or "collaborating" or "following" or "reviewing") || calendarMode is not ("day" or "week" or "month") || date?.Year is < 2000 or > 2099 || status.HasValue && !Enum.IsDefined(status.Value) || priority.HasValue && !Enum.IsDefined(priority.Value)) return BadRequest("Bộ lọc không hợp lệ.");
        var actor = await PersonalSpaceAccess.EmployeeIdAsync(db, User, ct);
        var preferences = await db.WorkWorkspaceUserPreferences.AsNoTracking().Where(p => p.UserId == UserId).ToDictionaryAsync(p => p.WorkspaceId, ct);
        var spaces = await db.WorkWorkspaces.AsNoTracking().OrderBy(w => w.Name)
            .Select(w => new WorkWorkspaceTab(w.Id, w.Name, w.Color, w.Icon, 1 + w.Members.Count(m => m.IsActive), false, 0, w.IsArchived, Convert.ToBase64String(w.RowVersion))).ToListAsync(ct);
        spaces = spaces.Select(w => preferences.TryGetValue(w.Id, out var pref)
            ? w with { IsPinned = pref.IsPinned, SortOrder = pref.SortOrder, RowVersion = Convert.ToBase64String(pref.RowVersion) }
            : w with { SortOrder = int.MaxValue, RowVersion = "" })
            .OrderByDescending(w => w.IsPinned).ThenBy(w => w.SortOrder).ThenBy(w => w.Name).ToList();
        var selected = spaces.SingleOrDefault(w => w.Id == workspaceId);
        if (workspaceId.HasValue && selected == null) return NotFound();
        var readable = SystemWorkAccess.Readable(db, UserId!);
        var source = readable;
        if (workspaceId.HasValue) source = source.Where(t => t.WorkspaceId == workspaceId);
        else source = source.Where(t => !t.Workspace!.IsArchived || archivedSpaces);
        var tabCounts = await WorkTaskListQuery.TabCountsAsync(source, actor ?? -1, ct);
        if (tab != "all") source = source.Where(WorkWorkspaceAccess.RelationPredicate(actor ?? -1, tab));
        if (workGroupId.HasValue) {
            if (!workspaceId.HasValue || !await db.WorkGroups.AnyAsync(g => g.Id == workGroupId && g.WorkspaceId == workspaceId && !g.IsArchived, ct)) return BadRequest("Nhóm không thuộc không gian đang xem.");
            source = source.Where(t => t.WorkGroupId == workGroupId);
        }
        if (!string.IsNullOrWhiteSpace(keyword)) { var term = keyword.Trim(); source = source.Where(t => t.Title.Contains(term) || t.Code.Contains(term)); }
        if (priority.HasValue) source = source.Where(t => t.Priority == priority);
        var counters = await WorkTaskListQuery.CountersAsync(source, DateTime.UtcNow.AddHours(7), ct, status);
        if (status.HasValue) source = source.Where(t => t.Status == status);
        var calendarDate = date ?? DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        if(view=="calendar"){
            var start=calendarMode=="day"?calendarDate:calendarMode=="week"?calendarDate.AddDays(-((int)calendarDate.DayOfWeek+6)%7):new DateOnly(calendarDate.Year,calendarDate.Month,1);
            var until=calendarMode=="day"?start.AddDays(1):calendarMode=="week"?start.AddDays(7):start.AddMonths(1);
            source=WorkTaskMetadataQuery.DisplayCalendar(source,start.ToDateTime(TimeOnly.MinValue),until.ToDateTime(TimeOnly.MinValue),"due",DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7)));
        }
        ViewBag.CanExportWorkList = await permissions.AllowsAsync("PersonalWorkTasks.Export", ct: ct);
        if (exportList) return ViewBag.CanExportWorkList is true ? await ExportRows(source, ct) : Forbid();
        var total = view=="calendar" ? await source.CountAsync(ct) : counters.FilteredTotal;
        pageSize = view=="calendar"?500:pageSize is 25 or 50 or 100 ? pageSize : 25;
        page = Math.Clamp(page, 1, Math.Max(1, (total + pageSize - 1) / pageSize));
        var now = DateTime.UtcNow.AddHours(7);
        var rows = await source.AsNoTracking().OrderBy(t => t.DueAt).ThenByDescending(t => t.Id).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(t => new WorkTaskListItem(t.Id, t.Code, t.Title, t.Status, t.Priority, t.Progress, t.DueAt,
                t.AssignedToEmployee.LastName + " " + t.AssignedToEmployee.FirstName, t.CreatedByEmployee == null ? "Hệ thống" : t.CreatedByEmployee.LastName + " " + t.CreatedByEmployee.FirstName,
                null, t.Group == null ? null : t.Group.Name, readable.Count(c => c.ParentTaskId == t.Id), t.DueAt < now && t.Status != WorkTaskStatus.Completed && t.Status != WorkTaskStatus.Cancelled,
                t.ParentTaskId, t.WorkGroupId, t.CreatedByEmployeeId, t.AssignedToEmployeeId, t.ReviewerEmployeeId, t.WorkspaceId, t.Workspace!.Name, t.RowVersion, t.Workspace.IsArchived,
                t.Comments.Count(c=>!c.IsHidden), t.Attachments.Count(a=>!a.IsArchived), t.AcceptanceState, t.StartAt, t.CustomStatusId, t.CompletedAt)).ToListAsync(ct);
        var visibleIds = rows.Select(t => t.Id).ToArray();
        ViewBag.VisibleTaskLabels = await db.WorkTaskLabels.AsNoTracking().Include(l => l.Label).Where(l => visibleIds.Contains(l.WorkTaskId)).ToListAsync(ct);
        ViewBag.FilterStatuses = await db.WorkWorkspaceStatuses.AsNoTracking().Where(s => workspaceId == null || s.WorkspaceId == workspaceId).ToListAsync(ct);
        ViewBag.VisiblePriorities = await db.WorkWorkspacePriorities.AsNoTracking().Where(s => workspaceId == null || s.WorkspaceId == workspaceId).ToListAsync(ct);
        ViewBag.SystemWorkPage = true;
        ViewBag.ArchivedSpaces = archivedSpaces;
        ViewBag.CanCreateShared = selected is { IsArchived: false };
        ViewBag.CanCreateWorkspace = actor is not null &&
            await permissions.AllowsAsync("PersonalWorkspaces.Create", ct: ct);
        var memberWorkspace = actor.HasValue && workspaceId.HasValue
            ? await WorkWorkspaceAccess.Memberships(db, actor.Value).Include(w => w.Settings).Include(w => w.Members)
                .SingleOrDefaultAsync(w => w.Id == workspaceId, ct) : null;
        ViewBag.CanUseWorkspaceFeatures = memberWorkspace is not null;
        ViewBag.CanCreateSharedGroup = memberWorkspace is { IsArchived: false } &&
            WorkWorkspaceConfigurationPolicy.Allows(memberWorkspace, actor!.Value, "CreateGroup") &&
            await permissions.AllowsAsync("PersonalWorkspaces.CreateGroup", ct: ct);
        ViewBag.WorkspaceVersion = memberWorkspace is null ? "" : Convert.ToBase64String(memberWorkspace.RowVersion);
        ViewBag.CanReport = memberWorkspace is not null &&
            WorkWorkspaceConfigurationPolicy.Allows(memberWorkspace, actor!.Value, "Report") &&
            await permissions.AllowsAsync("PersonalWorkTasks.Report", ct: ct);
        if (memberWorkspace is not null)
            ViewBag.CanCreateShared = !memberWorkspace.IsArchived &&
                WorkWorkspaceConfigurationPolicy.Allows(memberWorkspace, actor!.Value, "Create") &&
                await permissions.AllowsAsync("WorkTasks.Create", ct: ct) &&
                await permissions.AllowsAsync("WorkTasks.SharedCreate", ct: ct);
        ViewBag.CurrentEmployeeId = actor;
        ViewBag.CurrentEmployeeName = actor.HasValue ? await db.Employees.Where(e => e.EmployeeID == actor).Select(e => e.LastName + " " + e.FirstName).SingleAsync(ct) : "Hệ thống";
        ViewBag.DefaultPrivacy = memberWorkspace?.Settings.DefaultPrivacy;
        ViewBag.CanQuickCreateShared = memberWorkspace is not null && ViewBag.CanCreateShared is true;
        ViewBag.WorkGroupId = workGroupId;
        ViewBag.ColumnsJson = WorkTablePreferences.Read(JsonSerializer.Serialize(WorkTablePreferences.Defaults()
            .Select(c => c.Id == "source" && workspaceId.HasValue ? c with { Visible = false } : c), ShiftRules.Json));
        var groups = workspaceId.HasValue ? await db.WorkGroups.AsNoTracking().Where(g => g.WorkspaceId == workspaceId && !g.IsArchived)
            .OrderBy(g => g.SortOrder).ThenBy(g => g.Id).ToListAsync(ct) : [];
        var groupFacts = workspaceId.HasValue ? await source.Select(t => new { t.WorkGroupId, t.Progress,
            Leaf = !readable.Any(c => c.ParentTaskId == t.Id) }).ToListAsync(ct) : [];
        var sharedGroups = groups.Select(g => new WorkGroupItem(g.Id, g.Name, g.Color,
            groupFacts.Count(t => t.WorkGroupId == g.Id), g.IsCollapsed,
            groupFacts.Where(t => t.WorkGroupId == g.Id && t.Leaf).Select(t => (decimal?)t.Progress).Average() ?? 0)).ToList();
        ViewBag.UngroupedCount = groupFacts.Count(t => t.WorkGroupId == null || !groups.Any(g => g.Id == t.WorkGroupId));
        var nested=rows.Where(child=>child.ParentTaskId.HasValue && rows.Any(parent=>parent.Id==child.ParentTaskId && parent.WorkspaceId==child.WorkspaceId)).ToList();
        var tree=nested.GroupBy(t=>t.ParentTaskId!.Value).ToDictionary(g=>g.Key,g=>(IReadOnlyList<WorkTaskListItem>)g.ToList());
        ViewData["ChildrenByTask"]=view=="list"?tree:new Dictionary<int,IReadOnlyList<WorkTaskListItem>>();
        var nestedIds=nested.Select(t=>t.Id).ToHashSet();
        var model = new MyWorkViewModel { Space = "shared", Tab = tab, TabCounts = tabCounts, SharedGroups = sharedGroups, ViewMode = view, WorkspaceId = workspaceId, SelectedWorkspace = selected,
            Workspaces = spaces, Tasks = view=="list"?rows.Where(t=>!nestedIds.Contains(t.Id)).ToList():rows, ChildrenByTask=tree, Counters = counters, Page = page, PageSize = pageSize, Total = total, Keyword = keyword,
            Status = status, Priority = priority, CalendarDate = calendarDate, CalendarMode = calendarMode };
        return Request.Headers["X-Work-List"] == "1" ? PartialView("Index", model) : View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveTabs(WorkWorkspaceTabOrder[] items, CancellationToken ct)
    {
        if (!await SystemWorkAccess.IsAdmin(db, UserId, ct)) return Forbid();
        if (!ModelState.IsValid || items.Length > 1000 || items.Select(i => i.WorkspaceId).Distinct().Count() != items.Length || items.Any(i => i.SortOrder is < 0 or > 10000)) return BadRequest();
        var ids = items.Select(i => i.WorkspaceId).ToArray();
        if (await db.WorkWorkspaces.CountAsync(w => ids.Contains(w.Id), ct) != ids.Length) return BadRequest("Dự án không còn tồn tại.");
        var preferences = await db.WorkWorkspaceUserPreferences.Where(p => p.UserId == UserId && ids.Contains(p.WorkspaceId)).ToDictionaryAsync(p => p.WorkspaceId, ct);
        foreach (var item in items) {
            var pref = preferences.GetValueOrDefault(item.WorkspaceId);
            if (pref == null) {
                if (item.RowVersion.Length != 0) return Conflict("Tab đã thay đổi.");
                pref = new() { UserId = UserId!, WorkspaceId = item.WorkspaceId };
                db.WorkWorkspaceUserPreferences.Add(pref);
                preferences.Add(item.WorkspaceId, pref);
            }
            else if (item.RowVersion != Convert.ToBase64String(pref.RowVersion)) return Conflict("Thứ tự tab đã thay đổi, hãy tải lại.");
            pref.SortOrder = item.SortOrder;
            pref.IsPinned = item.IsPinned;
        }
        await db.SaveChangesAsync(ct);
        return Ok(new { tabs = preferences.Values.Select(p => new { workspaceId = p.WorkspaceId, rowVersion = Convert.ToBase64String(p.RowVersion), p.IsPinned, p.SortOrder }) });
    }

    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<IActionResult> Export(int? workspaceId, string? keyword, WorkTaskStatus? status, WorkTaskPriority? priority,
        string view = "list", bool archivedSpaces = false, DateOnly? date = null, string calendarMode = "month", string tab = "all", int? workGroupId = null, CancellationToken ct = default)
    {
        exportList = true;
        return Index(workspaceId, keyword, status, priority, view, archivedSpaces: archivedSpaces, date: date, calendarMode: calendarMode, tab: tab, workGroupId: workGroupId, ct: ct);
    }

    private async Task<IActionResult> ExportRows(IQueryable<WorkTask> source, CancellationToken ct)
    {
        var ids = await source.OrderBy(t => t.DueAt).ThenByDescending(t => t.Id).Select(t => t.Id).Take(10001).ToListAsync(ct);
        if (ids.Count > 10000) return BadRequest("Có hơn 10.000 công việc phù hợp. Thu hẹp bộ lọc để xuất đầy đủ.");
        var facts = ids.Count == 0 ? [] : await WorkspaceReportQuery.Facts(source.Where(t => ids.Contains(t.Id)), new() { AsOf = DateTime.UtcNow }).ToListAsync(ct);
        var positions = ids.Select((id, index) => (id, index)).ToDictionary(p => p.id, p => p.index);
        facts = facts.OrderBy(t => positions[t.Id]).ToList();
        if (facts.Count != ids.Count) return Conflict("Dữ liệu vừa thay đổi. Làm mới bảng rồi xuất lại.");
        var spaces = facts.Where(t => t.WorkspaceId.HasValue).Select(t => t.WorkspaceId!.Value).Distinct().ToArray();
        var statuses = await db.WorkWorkspaceStatuses.AsNoTracking().Where(s => spaces.Contains(s.WorkspaceId)).ToListAsync(ct);
        var priorities = await db.WorkWorkspacePriorities.AsNoTracking().Where(p => spaces.Contains(p.WorkspaceId)).ToListAsync(ct);
        var bytes = WorkTaskListExcel.Create(facts, "Phân công công việc", Request.QueryString.Value ?? "", statuses, priorities);
        db.AuditLogs.Add(new() { UserID = UserId, UserName = User.Identity?.Name, EntityName = "WorkTaskExport", EntityID = UserId ?? "",
            Action = "Export", Description = "Xuất bảng Phân công công việc theo phạm vi đọc và bộ lọc hiện hành.",
            NewValues = JsonSerializer.Serialize(new { Count = facts.Count, Filters = Request.QueryString.Value }), CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync(ct);
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "Phan-cong-cong-viec.xlsx");
    }

    [HttpGet]
    public async Task<IActionResult> Create(int? workspaceId, CancellationToken ct)
    {
        if (!await SystemWorkAccess.IsAdmin(db, UserId, ct)) return Forbid();
        var workspace = await db.WorkWorkspaces.AsNoTracking().Include(w => w.Settings).SingleOrDefaultAsync(w => w.Id == workspaceId && !w.IsArchived, ct);
        if (workspace == null) return BadRequest("Chọn một không gian đang hoạt động để phân công.");
        var model = new SystemWorkCreateModel { Space = "shared", WorkspaceId = workspace.Id, Privacy = workspace.Settings.DefaultPrivacy,
            WorkspaceVersion = Convert.ToBase64String(workspace.RowVersion), RequiresReview = workspace.Settings.DefaultRequiresReview };
        await Populate(model, ct);
        return Request.Headers["X-Work-Modal"] == "1" ? PartialView("Create", model) : View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(SystemWorkCreateModel model, CancellationToken ct)
    {
        if (!await SystemWorkAccess.IsAdmin(db, UserId, ct)) return Forbid();
        if (model.Space != "shared" || !model.WorkspaceId.HasValue || model.ParentTaskId.HasValue || model.PersonalGroupId.HasValue ||
            !string.IsNullOrEmpty(model.InitialGroupName) || !string.IsNullOrEmpty(model.DraftTreeJson) || model.InstructionFiles.Count > 0 || model.ComposerLibraryId.HasValue || model.SourceChecklistId.HasValue)
            return BadRequest("Biểu mẫu phân công chỉ tạo công việc trong không gian chung.");
        if (model.RequestId == Guid.Empty) return BadRequest("Thiếu mã yêu cầu.");
        if (!ModelState.IsValid) return await FormError(model, ct);
        var code = "CV-" + model.RequestId.ToString("N").ToUpperInvariant();
        var previous = await db.WorkTasks.AsNoTracking().SingleOrDefaultAsync(t => t.Code == code, ct);
        if (previous != null) {
            if (previous.CreatedByUserId != UserId || previous.WorkspaceId != model.WorkspaceId || previous.CreatedByEmployeeId != model.IssuerEmployeeId) return Conflict("Mã yêu cầu đã được sử dụng.");
            return Success(previous);
        }
        var workspace = await db.WorkWorkspaces.Include(w => w.Members).Include(w => w.Settings).SingleOrDefaultAsync(w => w.Id == model.WorkspaceId && !w.IsArchived, ct);
        if (workspace == null) return Conflict("Không gian đã lưu trữ hoặc không còn tồn tại.");
        if (model.WorkspaceVersion != Convert.ToBase64String(workspace.RowVersion)) return Conflict("Không gian đã thay đổi. Hãy mở lại biểu mẫu.");
        if (model.WorkGroupId.HasValue && !await db.WorkGroups.AnyAsync(g => g.Id == model.WorkGroupId && g.WorkspaceId == workspace.Id && !g.IsArchived, ct)) return BadRequest("Nhóm công việc không thuộc không gian đã chọn.");
        WorkTaskEditingPolicy.Validate(model);
        model.RequiresReview |= workspace.Settings.DefaultRequiresReview;
        model.ReviewerEmployeeId = model.RequiresReview ? model.ReviewerEmployeeId ?? model.IssuerEmployeeId : null;
        if (model.RequiresReview && !model.ReviewerEmployeeId.HasValue) {
            ModelState.AddModelError(nameof(model.ReviewerEmployeeId), "Hệ thống không thể nghiệm thu. Hãy chọn người nghiệm thu.");
            return await FormError(model, ct);
        }
        var assignee = await db.Employees.AsNoTracking().SingleOrDefaultAsync(e => e.EmployeeID == model.AssignedToEmployeeId && e.isActive, ct);
        if (assignee == null) return BadRequest("Người phụ trách không còn hoạt động.");
        var task = new WorkTask { Code = code, Title = model.Title.Trim(), Description = model.Description?.Trim(), CreatedByEmployeeId = model.IssuerEmployeeId,
            CreatedByUserId = UserId, AssignedToEmployeeId = assignee.EmployeeID, BranchId = assignee.BranchID, DepartmentId = assignee.DepartmentID,
            WorkspaceId = workspace.Id, WorkGroupId = model.WorkGroupId, StartAt = model.StartAt, DueAt = model.DueAt, Priority = model.Priority,
            ProgressMethod = model.ProgressMethod, Weight = model.Weight, RequiresReview = model.RequiresReview, ReviewerEmployeeId = model.ReviewerEmployeeId,
            Privacy = WorkWorkspaceConfigurationPolicy.ForNewTask(workspace.Settings, model.Privacy, false) };
        task.Visibility = task.Privacy == WorkTaskPrivacy.Public ? WorkTaskVisibility.Shared : WorkTaskVisibility.Private;
        WorkTaskEditor.SetParticipants(task, model.Collaborators, model.Followers);
        var validator = new WorkTaskEditor(db, permissions, -1, (_, _) => Task.FromResult(true), UserId);
        // Admin may assign globally; recipients still need active membership and their own module permissions.
        await validator.ValidatePeople(task, workspace, null, ct, revalidate: true, assignmentAuthority: false);
        await validator.ValidateReviewer(task, ct);
        WorkTaskWorkflowPolicy.Snapshot(task, workspace.Settings);
        await WorkTaskMetadataService.Initialize(db, task, ct);
        db.WorkTasks.Add(task);
        db.WorkTaskHistories.Add(new() { Task = task, ActorEmployeeId = null, ActorUserId = UserId, Action = "Created",
            AfterJson = JsonSerializer.Serialize(new { task.Title, task.CreatedByEmployeeId, task.CreatedByUserId, task.AssignedToEmployeeId, task.WorkspaceId, task.DueAt }),
            Note = "SuperAdmin phân công; người giao: " + (model.IssuerEmployeeId.HasValue ? "nhân viên được chọn" : "Hệ thống") });
        await db.SaveChangesAsync(ct);
        db.AuditLogs.Add(new() { UserID = UserId, UserName = User.Identity?.Name, Action = "Create", EntityName = "WorkTask", EntityID = task.Id.ToString(),
            NewValues = JsonSerializer.Serialize(new { task.Title, task.CreatedByEmployeeId, task.CreatedByUserId, task.AssignedToEmployeeId, task.WorkspaceId }), Description = "SuperAdmin phân công công việc" });
        await WorkTaskNotices.Emit(db, permissions, task, [task.AssignedToEmployeeId], WorkNoticeKind.Assigned, "WorkTask.Assigned:" + task.Id, "Bạn được giao công việc", ct);
        await db.SaveChangesAsync(ct);
        return Success(task);
    }

    [HttpGet]
    public async Task<IActionResult> SearchEmployees(string? q, int? workspaceId, CancellationToken ct)
    {
        if (!await SystemWorkAccess.IsAdmin(db, UserId, ct)) return Forbid();
        return Json(await People(workspaceId, q, ct));
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        if (!await SystemWorkAccess.IsAdmin(db, UserId, ct)) return Forbid();
        var inner = new MyWorkController(db, permissions, environment) { ControllerContext = ControllerContext, ViewData = ViewData, TempData = TempData };
        return await inner.SystemAssignmentDetails(id, SystemWorkAccess.Readable(db, UserId!), ct);
    }

    private IActionResult Success(WorkTask task) => Request.Headers["X-Work-Ajax"] == "1" ? Json(new { id = task.Id, title = task.Title }) : RedirectToAction(nameof(Index), new { workspaceId = task.WorkspaceId });
    private async Task<IActionResult> FormError(SystemWorkCreateModel model, CancellationToken ct)
    {
        if (Request.Headers["X-Work-Ajax"] == "1") return BadRequest(new { errors = ModelState.Where(p => p.Value!.Errors.Count > 0).ToDictionary(p => p.Key, p => p.Value!.Errors.Select(e => e.ErrorMessage).ToArray()) });
        await Populate(model, ct); return View("Create", model);
    }
    private async Task Populate(SystemWorkCreateModel model, CancellationToken ct)
    {
        ViewBag.SystemWorkPage = true;
        ViewBag.Employees = await People(model.WorkspaceId, null, ct);
        var selected = model.Collaborators.Concat(model.Followers).Append(model.AssignedToEmployeeId).Concat(model.IssuerEmployeeId.HasValue ? [model.IssuerEmployeeId.Value] : []).Concat(model.ReviewerEmployeeId.HasValue ? [model.ReviewerEmployeeId.Value] : []).ToArray();
        ViewBag.SelectedTaskPeople = await db.Employees.AsNoTracking().Where(e => selected.Contains(e.EmployeeID)).Select(e => new WorkEmployeeLookup(e.EmployeeID, e.EmployeeCode, e.LastName + " " + e.FirstName, null, null)).ToListAsync(ct);
        ViewBag.SharedGroups = await db.WorkGroups.AsNoTracking().Where(g => g.WorkspaceId == model.WorkspaceId && !g.IsArchived).OrderBy(g => g.SortOrder).Select(g => new WorkGroupItem(g.Id, g.Name, g.Color, 0, g.IsCollapsed, 0)).ToListAsync(ct);
        ViewBag.TaskWorkspaces = await db.WorkWorkspaces.AsNoTracking().Where(w => !w.IsArchived).OrderBy(w => w.Name).Select(w => new WorkWorkspaceTab(w.Id, w.Name, w.Color, w.Icon, 0, false, 0, false, "")).ToListAsync(ct);
    }
    private async Task<List<WorkEmployeeLookup>> People(int? workspaceId, string? q, CancellationToken ct)
    {
        if (workspaceId is not > 0 || !await db.WorkWorkspaces.AnyAsync(w => w.Id == workspaceId && !w.IsArchived, ct)) return [];
        var people = db.Employees.AsNoTracking().Where(e => e.isActive && db.Users.Any(u => u.EmployeeID == e.EmployeeID && u.isActive && (u.LockoutEnd == null || u.LockoutEnd <= DateTimeOffset.UtcNow)) &&
            db.WorkWorkspaces.Any(w => w.Id == workspaceId && (w.OwnerEmployeeId == e.EmployeeID || w.Members.Any(m => m.EmployeeId == e.EmployeeID && m.IsActive))));
        if (!string.IsNullOrWhiteSpace(q)) { var term = q.Trim(); people = people.Where(e => (e.LastName + " " + e.FirstName).Contains(term) || e.EmployeeCode.Contains(term)); }
        return await people.OrderBy(e => e.EmployeeCode).Take(50).Select(e => new WorkEmployeeLookup(e.EmployeeID, e.EmployeeCode, e.LastName + " " + e.FirstName, null, null)).ToListAsync(ct);
    }
}
