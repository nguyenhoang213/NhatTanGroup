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
public sealed partial class MyWorkController(ApplicationDbContext db, PermissionService permissions, IWebHostEnvironment environment) : Controller
{
    private string? UserId => User.FindFirstValue(ClaimTypes.NameIdentifier);

    [HttpGet]
    public async Task<IActionResult> Index(string tab = "all", string view = "list", string? keyword = null,
        WorkTaskStatus? status = null, WorkTaskPriority? priority = null, int? groupId = null, int? workGroupId = null, string space = "personal",
        string? assignee = null, DateOnly? due = null, int? departmentId = null,
        string sort = "due", DateOnly? date = null, string calendarMode = "month", int page = 1,
        int? workspaceId = null, int? sourceWorkspaceId = null, bool archivedSpaces = false, int? labelId=null, int? customStatusId=null, int? fieldId=null, string? fieldValue=null, string kanbanGroup="status", string calendarBasis="due", bool noDeadline=false, string? creator=null, DateOnly? fromDate=null, DateOnly? toDate=null, string? datePreset=null, CancellationToken ct = default, int pageSize = 25, string? groupBy = null)
    {
        if (!ModelState.IsValid) return BadRequest("Bộ lọc không hợp lệ.");
        var employeeId = await CurrentEmployeeId(ct);
        if (employeeId is null || !await HasPersonalPermission("WorkTasks.View", employeeId.Value, ct)) return Forbid();
        if (space == "shared" && workspaceId == null) return BadRequest("Hãy chọn không gian cụ thể.");
        var memberships = WorkWorkspaceAccess.Memberships(db, employeeId.Value);
        var prefs = await db.WorkWorkspaceUserPreferences.AsNoTracking().Where(p => p.UserId == UserId).ToListAsync(ct);
        var spaces = await memberships.AsNoTracking().Select(w => new { w.Id, w.Name, w.Color, w.Icon, w.IsArchived,
            MemberCount = 1 + w.Members.Count(m => m.IsActive) }).ToListAsync(ct);
        var tabs = spaces.Select(w => { var pref = prefs.SingleOrDefault(p => p.WorkspaceId == w.Id);
            return new WorkWorkspaceTab(w.Id, w.Name, w.Color, w.Icon, w.MemberCount, pref?.IsPinned ?? false, pref?.SortOrder ?? int.MaxValue,
                w.IsArchived, pref == null ? "" : Convert.ToBase64String(pref.RowVersion)); }).OrderByDescending(w => w.IsPinned).ThenBy(w => w.SortOrder).ThenBy(w => w.Name).ToList();
        var selected = workspaceId.HasValue ? tabs.SingleOrDefault(w => w.Id == workspaceId) : null;
        if (workspaceId.HasValue && selected == null) return Forbid();
        var shared = selected != null;
        if (shared && !await HasPersonalPermission("WorkTasks.SharedView", employeeId.Value, ct)) return Forbid();
        if (sourceWorkspaceId is > 0 && !tabs.Any(w => w.Id == sourceWorkspaceId)) return Forbid();
        var canViewGroups = await HasPersonalPermission("PersonalWorkGroups.View", employeeId.Value, ct);
        if (groupId.HasValue && !canViewGroups) return Forbid();
        var currentWorkspace = shared ? await memberships.Include(w => w.Members).Include(w => w.Settings).SingleAsync(w => w.Id == workspaceId, ct) : null;
        var personalPreference=await db.WorkUserPreferences.AsNoTracking().SingleOrDefaultAsync(p=>p.UserId==UserId,ct);
        var sourcePreference=prefs.SingleOrDefault(p=>p.WorkspaceId==workspaceId);
        if(!Request.Query.ContainsKey("view")) view=(shared ? sourcePreference?.ViewMode ?? currentWorkspace!.DefaultView : personalPreference?.ViewMode) ?? "list";
        if(!WorkWorkspaceConfigurationPolicy.ValidView(view)) view="list";
        var savedFilters=_exportResolvedFilters?new Dictionary<string,string>():WorkTablePreferences.Filters(shared?sourcePreference?.FilterJson:personalPreference?.FilterJson);
        ViewBag.SavedFiltersJson = JsonSerializer.Serialize(savedFilters);
        string? Saved(string key)=>Request.Query.ContainsKey(key)?null:savedFilters.GetValueOrDefault(key);
        groupBy ??= Saved("groupBy") ?? "source";
        if (!WorkPersonalGrouping.Valid(groupBy)) return BadRequest("Cách phân nhóm không hợp lệ.");
        if (shared && groupBy is "personal") groupBy = "source";
        keyword ??= Saved("keyword");assignee ??= Saved("assignee");creator ??= Saved("creator");
        if(labelId==null && int.TryParse(Saved("labelId"),out var savedLabel))labelId=savedLabel;
        if(customStatusId==null && int.TryParse(Saved("customStatusId"),out var savedCustom))customStatusId=savedCustom;
        if(fieldId==null && int.TryParse(Saved("fieldId"),out var savedField))fieldId=savedField;
        fieldValue??=Saved("fieldValue");kanbanGroup=Saved("kanbanGroup")??kanbanGroup;calendarBasis=Saved("calendarBasis")??calendarBasis;
        // Label/custom-field controls have been removed; historical saved filters must not silently hide tasks.
        labelId=null;fieldId=null;fieldValue=null;
        if(bool.TryParse(Saved("noDeadline"),out var savedNoDeadline))noDeadline=savedNoDeadline;
        if(status==null && Enum.TryParse<WorkTaskStatus>(Saved("status"),out var savedStatus))status=savedStatus;
        if(priority==null && Enum.TryParse<WorkTaskPriority>(Saved("priority"),out var savedPriority))priority=savedPriority;
        if(groupId==null && int.TryParse(Saved("groupId"),out var savedGroup))groupId=savedGroup;
        if(workGroupId==null && int.TryParse(Saved("workGroupId"),out var savedWorkGroup))workGroupId=savedWorkGroup;
        if(!shared && sourceWorkspaceId==null && int.TryParse(Saved("sourceWorkspaceId"),out var savedSource))sourceWorkspaceId=savedSource;
        if(sourceWorkspaceId is >0 && !tabs.Any(w=>w.Id==sourceWorkspaceId)) sourceWorkspaceId=null;
        if(fromDate==null && DateOnly.TryParse(Saved("fromDate"),out var savedFrom))fromDate=savedFrom;
        if(toDate==null && DateOnly.TryParse(Saved("toDate"),out var savedTo))toDate=savedTo;
        datePreset??=Request.Query.ContainsKey("fromDate") || Request.Query.ContainsKey("toDate")?"custom":Saved("datePreset");
        WorkTaskDateRange range;
        var filterToday=DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        try { range=WorkTaskDateRange.Resolve(datePreset,fromDate,toDate,filterToday); }
        catch(RequestRuleException error){return BadRequest(error.Message);}
        sort=Saved("sort")??sort;
        if(!Request.Query.ContainsKey("groupId") && groupId.HasValue && !await db.WorkPersonalGroups.AnyAsync(g=>g.Id==groupId && g.EmployeeId==employeeId && !g.IsArchived,ct))groupId=null;
        if(!Request.Query.ContainsKey("workGroupId") && workGroupId.HasValue && (!shared || !await db.WorkGroups.AnyAsync(g=>g.Id==workGroupId && g.WorkspaceId==workspaceId && !g.IsArchived,ct)))workGroupId=null;
        if(groupId.HasValue && !canViewGroups)return Forbid();
        ViewBag.ColumnsJson=WorkTablePreferences.Read(shared ? sourcePreference?.ColumnsJson : personalPreference?.ColumnsJson);
        ViewBag.PreferenceVersion=Convert.ToBase64String((shared ? sourcePreference?.RowVersion : personalPreference?.RowVersion) ?? []);
        ViewBag.DefaultPrivacy=currentWorkspace?.Settings.DefaultPrivacy;
        ViewBag.CanMovePersonal=!shared && canViewGroups && await HasPersonalPermission("PersonalWorkGroups.Edit",employeeId.Value,ct);
        ViewBag.CanMoveShared=shared && WorkWorkspaceConfigurationPolicy.Allows(currentWorkspace!,employeeId.Value,"MoveTask") && await HasPersonalPermission("PersonalWorkspaces.MoveTask",employeeId.Value,ct);
        ViewBag.ArchivedPersonalGroups=canViewGroups ? await db.WorkPersonalGroups.AsNoTracking().Where(g=>g.EmployeeId==employeeId && g.IsArchived).OrderBy(g=>g.Name).ToListAsync(ct) : new List<WorkPersonalGroup>();
        ViewBag.WorkspaceVersion = currentWorkspace == null ? "" : Convert.ToBase64String(currentWorkspace.RowVersion);
        ViewBag.CanCreateWorkspace = await HasPersonalPermission("PersonalWorkspaces.Create", employeeId.Value, ct);
        ViewBag.CanReport=
            await HasPersonalPermission("PersonalWorkTasks.Report",employeeId.Value,ct) && (!shared || WorkWorkspaceConfigurationPolicy.Allows(currentWorkspace!,employeeId.Value,"Report"));
        ViewBag.CanSaveTabs = await HasPersonalPermission("PersonalWorkTasks.SavePreference", employeeId.Value, ct);
        ViewBag.ArchivedSpaces = archivedSpaces;
        ViewBag.CanCreate = !shared && await HasPersonalPermission("WorkTasks.Create", employeeId.Value, ct);
        ViewBag.CanManageLibrary = await HasPersonalPermission("PersonalWorkTasks.ManageTemplates", employeeId.Value, ct);
        ViewBag.CanCreateChildRow = await HasPersonalPermission("WorkTasks.Create", employeeId.Value, ct);
        ViewBag.CanChangeTaskStatus = await HasPersonalPermission("WorkTasks.Progress",employeeId.Value,ct) || await HasPersonalPermission("WorkTasks.Review",employeeId.Value,ct);
        ViewBag.CanInlineDeadline = await HasPersonalPermission("PersonalWorkTasks.Edit",employeeId.Value,ct);
        ViewBag.DeadlineEditableWorkspaceIds = (await memberships.Where(w=>!w.IsArchived && (w.OwnerEmployeeId==employeeId || w.Members.Any(m=>m.EmployeeId==employeeId && m.IsActive && m.Role==WorkWorkspaceRole.Manager) || w.Settings.MembersCanEditTasks)).Select(w=>w.Id).ToListAsync(ct)).ToHashSet();
        ViewBag.CanCreatePersonalGroups = canViewGroups && await HasPersonalPermission("PersonalWorkGroups.Create", employeeId.Value, ct);
        ViewBag.CanCreateShared = shared && !selected!.IsArchived && WorkWorkspaceConfigurationPolicy.Allows(currentWorkspace!, employeeId.Value,"Create")
            && await HasPersonalPermission("WorkTasks.Create", employeeId.Value, ct) && await HasPersonalPermission("WorkTasks.SharedCreate", employeeId.Value, ct);
        ViewBag.CanCreateSharedGroup = shared && !selected!.IsArchived && WorkWorkspaceConfigurationPolicy.Allows(currentWorkspace!, employeeId.Value,"CreateGroup")
            && await HasPersonalPermission("PersonalWorkspaces.CreateGroup", employeeId.Value, ct);
        ViewBag.CurrentEmployeeId = employeeId.Value;
        ViewBag.CanBulkPriority=await HasPersonalPermission("PersonalWorkTasks.Edit",employeeId.Value,ct);
        ViewBag.CanBulkArchive=await HasPersonalPermission("PersonalWorkTasks.Delete",employeeId.Value,ct);
        ViewBag.CanBulkPersonal=canViewGroups && await HasPersonalPermission("PersonalWorkGroups.Edit",employeeId.Value,ct);
        ViewBag.CanBulk=ViewBag.CanBulkPriority is true || ViewBag.CanBulkArchive is true || ViewBag.CanBulkPersonal is true;
        ViewBag.CanArchiveTask=await HasPersonalPermission("PersonalWorkTasks.Delete",employeeId.Value,ct);
        ViewBag.ArchiveAllowedWorkspaceIds=(await memberships.Where(w=>w.OwnerEmployeeId==employeeId || w.Members.Any(m=>m.EmployeeId==employeeId && m.IsActive && m.Role==WorkWorkspaceRole.Manager) || w.Settings.MembersCanArchiveTasks).Select(w=>w.Id).ToListAsync(ct)).ToHashSet();
        ViewBag.CurrentEmployeeName = await db.Employees.Where(e => e.EmployeeID == employeeId).Select(e => e.LastName + " " + e.FirstName).SingleAsync(ct);
        var canReadShared = await HasPersonalPermission("WorkTasks.SharedView", employeeId.Value, ct);
        if(!_exportWorkList)await new WorkTaskAutoStartService(db).StartDue(employeeId.Value, ct);
        var allowed = WorkWorkspaceAccess.Readable(db, employeeId.Value).Where(t => t.WorkspaceId == null || canReadShared);
        var readableIds = allowed.Select(t => t.Id);
        IQueryable<WorkTask> Source(string relation) {
            var query = WorkWorkspaceAccess.Personal(db, employeeId.Value, relation).Where(t => t.WorkspaceId == null || canReadShared);
            if (shared) {
                query = allowed.Where(t => t.WorkspaceId == workspaceId);
                if (relation != "all") { var relationIds = WorkWorkspaceAccess.Personal(db, employeeId.Value, relation).Select(r => r.Id); query = query.Where(t => relationIds.Contains(t.Id)); }
            }
            if (!shared && sourceWorkspaceId.HasValue) query = sourceWorkspaceId == 0 ? query.Where(t => t.WorkspaceId == null) : query.Where(t => t.WorkspaceId == sourceWorkspaceId);
            return query;
        }
        var tasks = Source("all");
        if (groupId.HasValue) {
            if (!await db.WorkPersonalGroups.AnyAsync(g => g.Id == groupId && g.EmployeeId == employeeId && !g.IsArchived, ct)) return Forbid();
            tasks = tasks.Where(t => db.WorkPersonalGroupTasks.Any(l => l.WorkTaskId == t.Id && l.WorkPersonalGroupId == groupId));
        }
        if (workGroupId.HasValue) {
            if (!shared || !await db.WorkGroups.AnyAsync(g => g.Id == workGroupId && g.WorkspaceId == workspaceId && !g.IsArchived, ct)) return Forbid();
            tasks = tasks.Where(t => t.WorkGroupId == workGroupId);
        }
        if (!string.IsNullOrWhiteSpace(keyword)) { var term = keyword.Trim(); tasks = tasks.Where(t => t.Title.Contains(term) || t.Code.Contains(term)); }
        if (!string.IsNullOrWhiteSpace(assignee)) { var term = assignee.Trim(); tasks = tasks.Where(t => (t.AssignedToEmployee.LastName + " " + t.AssignedToEmployee.FirstName).Contains(term) || t.AssignedToEmployee.EmployeeCode.Contains(term)); }
        if (!string.IsNullOrWhiteSpace(creator)) { var term = creator.Trim(); tasks = tasks.Where(t => (t.CreatedByEmployee==null ? "Hệ thống" : t.CreatedByEmployee.LastName + " " + t.CreatedByEmployee.FirstName).Contains(term) || t.CreatedByEmployee!=null && t.CreatedByEmployee.EmployeeCode.Contains(term)); }
        if (due.HasValue) { var from = due.Value.ToDateTime(TimeOnly.MinValue); var until = from.AddDays(1); tasks = WorkTaskMetadataQuery.Calendar(tasks,from,until,calendarBasis); }
        tasks=range.Apply(tasks,filterToday);
        if (priority.HasValue) tasks = tasks.Where(t => t.Priority == priority);
        if(kanbanGroup is not ("status" or "assignee" or "group"))kanbanGroup="status";
        if(calendarBasis is not ("due" or "start" or "span"))calendarBasis="due";
        var metadataSpaces=tabs.Where(w=>canReadShared && (!workspaceId.HasValue || w.Id==workspaceId)).Select(w=>w.Id).ToArray();
        var metadataFields=metadataSpaces.Length == 0 ? new List<WorkCustomFieldDefinition>() : await db.WorkCustomFieldDefinitions.AsNoTracking().Include(f=>f.Options).Where(f=>metadataSpaces.Contains(f.WorkspaceId)).OrderBy(f=>f.SortOrder).ToListAsync(ct);
        ViewBag.FilterMetadataFields=metadataFields.Where(f=>f.AllowFilter).ToList();
        ViewBag.FilterLabels=metadataSpaces.Length == 0 ? new List<WorkWorkspaceLabel>() : await db.WorkWorkspaceLabels.AsNoTracking().Where(l=>metadataSpaces.Contains(l.WorkspaceId)).OrderBy(l=>l.Name).ToListAsync(ct);
        ViewBag.FilterStatuses=metadataSpaces.Length == 0 ? new List<WorkWorkspaceStatus>() : await db.WorkWorkspaceStatuses.AsNoTracking().Where(s=>metadataSpaces.Contains(s.WorkspaceId)).OrderBy(s=>s.SortOrder).ToListAsync(ct);
        var filterField=fieldId.HasValue?metadataFields.SingleOrDefault(f=>f.Id==fieldId && f.AllowFilter):null;
        if(fieldId.HasValue && filterField==null){if(Request.Query.ContainsKey("fieldId"))return BadRequest("Trường lọc không thuộc phạm vi nguồn hiện tại.");fieldId=null;fieldValue=null;}
        ViewBag.FilterMetadataPeople=filterField?.Type==WorkCustomFieldType.Employee?await db.Employees.AsNoTracking().Where(e=>e.isActive && db.Users.Any(u=>u.EmployeeID==e.EmployeeID && u.isActive) && db.WorkWorkspaces.Any(w=>w.Id==filterField.WorkspaceId && (w.OwnerEmployeeId==e.EmployeeID || w.Members.Any(m=>m.EmployeeId==e.EmployeeID && m.IsActive))))
            .OrderBy(e=>e.EmployeeCode).Select(e=>new WorkEmployeeLookup(e.EmployeeID,e.EmployeeCode,e.LastName+" "+e.FirstName,null,null)).ToListAsync(ct):new List<WorkEmployeeLookup>();
        try{tasks=WorkTaskMetadataQuery.Filter(db,tasks,labelId,customStatusId,filterField,fieldValue);}
        catch(RequestRuleException error){return BadRequest(error.Message);}
        if(noDeadline)tasks=tasks.Where(t=>t.DueAt==null);
        ViewBag.NoDeadline=noDeadline;
        var today = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).DateTime;
        var calendarDate = date ?? range.From ?? range.To ?? DateOnly.FromDateTime(today);
        if (calendarMode is not ("day" or "week" or "month")) calendarMode = "month";
        if (view == "calendar") {
            var start = calendarMode == "day" ? calendarDate : calendarMode == "week" ? calendarDate.AddDays(-((int)calendarDate.DayOfWeek+6)%7) : new DateOnly(calendarDate.Year,calendarDate.Month,1);
            var end = calendarMode == "day" ? start.AddDays(1) : calendarMode == "week" ? start.AddDays(7) : start.AddMonths(1);
            var from = start.ToDateTime(TimeOnly.MinValue); var until = end.ToDateTime(TimeOnly.MinValue);
            tasks = WorkTaskMetadataQuery.DisplayCalendar(tasks,from,until,calendarBasis,DateOnly.FromDateTime(today));
        }
        var tabCounts = await WorkTaskListQuery.TabCountsAsync(status.HasValue ? tasks.Where(t => t.Status == status) : tasks, employeeId.Value, ct);
        if (tab != "all") tasks = tasks.Where(WorkWorkspaceAccess.RelationPredicate(employeeId.Value, tab));
        var counters = await WorkTaskListQuery.CountersAsync(tasks, today, ct, status);
        // Status cards describe the whole readable filter scope; selecting a card only narrows the list.
        if (status.HasValue) tasks = tasks.Where(t => t.Status == status);
        var total = view == "calendar" && counters.Total > 0 ? await tasks.CountAsync(ct) : counters.FilteredTotal;
        pageSize = view=="calendar"?500:pageSize is 25 or 50 or 100?pageSize:25;
        page = Math.Clamp(page,1,Math.Max(1,(int)(((long)total+pageSize-1)/pageSize)));
        tasks = sort switch { "newest" => tasks.OrderByDescending(t => t.CreatedAtUtc).ThenBy(t => t.Id), "priority" => tasks.OrderByDescending(t => t.Priority).ThenBy(t => t.DueAt).ThenBy(t => t.Id),
            "name" => tasks.OrderBy(t => t.Title).ThenBy(t => t.Id), "progress" => tasks.OrderByDescending(t => t.Progress).ThenBy(t => t.Id), _ => tasks.OrderBy(t => t.DueAt).ThenBy(t => t.Id) };
        ViewBag.WorkListExportUrl=Url.Action("Export","MyWork",new{tab,view,keyword,status,priority,groupId,workGroupId,space=shared?"shared":"personal",assignee,due=due?.ToString("yyyy-MM-dd"),departmentId,sort,date=calendarDate.ToString("yyyy-MM-dd"),calendarMode,workspaceId,sourceWorkspaceId,archivedSpaces,labelId,customStatusId,fieldId,fieldValue,kanbanGroup,calendarBasis,noDeadline,creator,fromDate=range.From?.ToString("yyyy-MM-dd"),toDate=range.To?.ToString("yyyy-MM-dd"),datePreset=range.Preset,resolved=true});
        var canExportSource=!shared || WorkWorkspaceConfigurationPolicy.Allows(currentWorkspace!,employeeId.Value,"Export");
        if(_exportWorkList && !canExportSource)return Forbid();
        if(_exportWorkList)return await ExportList(tasks,allowed,employeeId.Value,shared?currentWorkspace!.Name:"Personal",(string)ViewBag.WorkListExportUrl,ct);
        ViewBag.CanExportWorkList=false;
        if(canExportSource && await HasPersonalPermission("PersonalWorkTasks.Export",employeeId.Value,ct)){
            var exportable=WorkspaceReportQuery.Authorized(db,employeeId.Value,canReadShared,true).Select(t=>t.Id);
            ViewBag.CanExportWorkList=!await tasks.AnyAsync(t=>!exportable.Contains(t.Id),ct);
        }
        // Each authorized task appears once; child tasks remain discoverable without their parent.
        var items = total == 0 ? new List<WorkTaskListItem>() : await tasks.AsNoTracking().Skip((page-1)*pageSize).Take(pageSize).Select(x => new WorkTaskListItem(x.Id, x.Code, x.Title, x.Status, x.Priority, x.Progress, x.DueAt,
                x.AssignedToEmployee.LastName + " " + x.AssignedToEmployee.FirstName,
                x.CreatedByEmployee==null ? "Hệ thống" : x.CreatedByEmployee.LastName + " " + x.CreatedByEmployee.FirstName,
                null, x.Group == null ? null : x.Group.Name,
                db.WorkTasks.Count(child => child.ParentTaskId == x.Id && readableIds.Contains(child.Id)),
                x.DueAt < today && x.Status != WorkTaskStatus.Completed && x.Status != WorkTaskStatus.Cancelled,
                x.ParentTaskId, x.WorkGroupId, x.CreatedByEmployeeId, x.AssignedToEmployeeId, x.ReviewerEmployeeId,
                x.WorkspaceId, x.Workspace == null ? null : x.Workspace.Name, x.RowVersion, x.Workspace != null && x.Workspace.IsArchived,x.Comments.Count(c=>!c.IsHidden),x.Attachments.Count(a=>!a.IsArchived),x.AcceptanceState,x.StartAt,x.CustomStatusId,x.CompletedAt)).ToListAsync(ct);
        var ids = items.Select(t => t.Id).ToArray();
        ViewBag.VisibleTaskLabels=ids.Length == 0 ? new List<WorkTaskLabel>() : await db.WorkTaskLabels.AsNoTracking().Include(l=>l.Label).Where(l=>ids.Contains(l.WorkTaskId)).ToListAsync(ct);
        ViewBag.VisibleTaskValues=ids.Length == 0 ? new List<WorkTaskFieldValue>() : await db.WorkTaskFieldValues.AsNoTracking().Include(v=>v.Field).ThenInclude(f=>f.Options).Where(v=>ids.Contains(v.WorkTaskId) && v.Field.ShowInTable).ToListAsync(ct);
        ViewBag.VisiblePriorities=metadataSpaces.Length == 0 ? new List<WorkWorkspacePriority>() : await db.WorkWorkspacePriorities.AsNoTracking().Where(p=>metadataSpaces.Contains(p.WorkspaceId)).ToListAsync(ct);
        var links = await db.WorkPersonalGroupTasks.AsNoTracking().Where(l => ids.Contains(l.WorkTaskId) && l.Group.EmployeeId == employeeId && !l.Group.IsArchived)
            .Select(l => new { l.WorkTaskId,l.WorkPersonalGroupId }).ToListAsync(ct);
        var filteredIds = tasks.Select(t => t.Id);
        var personalGroups = db.WorkPersonalGroups.Where(g => canViewGroups && g.EmployeeId == employeeId && !g.IsArchived).OrderBy(g => g.SortOrder).ThenBy(g => g.Id);
        // Preserve the group list when no task matches, without compiling correlated task aggregates.
        var groups = total == 0
            ? await personalGroups.Select(g => new WorkPersonalGroupItem(g.Id,g.Name,g.Color,0,g.IsCollapsed,g.SortOrder,g.RowVersion,0m)).ToListAsync(ct)
            : await personalGroups
            .Select(g => new WorkPersonalGroupItem(g.Id,g.Name,g.Color,g.Tasks.Count(l => filteredIds.Contains(l.WorkTaskId)),g.IsCollapsed,g.SortOrder,g.RowVersion,g.Tasks.Where(l=>filteredIds.Contains(l.WorkTaskId) && !db.WorkTasks.Any(c=>c.ParentTaskId==l.WorkTaskId && readableIds.Contains(c.Id))).Average(l=>(decimal?)l.Task.Progress)??0)).ToListAsync(ct);
        var sharedGroups = shared ? (await WorkWorkspaceQueries.Groups(db,workspaceId!.Value,employeeId.Value,canReadShared,includeArchived:false).ToListAsync(ct)).Select(g=>new WorkGroupItem(g.Id,g.Name,g.Color,g.VisibleTasks,g.IsCollapsed,g.Progress)).ToList() : [];

        ViewBag.UngroupedCount = total == 0 ? 0 : shared ? await tasks.CountAsync(t => t.WorkGroupId == null || t.Group!.IsArchived, ct) : await tasks.CountAsync(t => !db.WorkPersonalGroupTasks.Any(l => l.WorkTaskId == t.Id && l.Group.EmployeeId == employeeId && !l.Group.IsArchived), ct);
        var personalMap = links.GroupBy(l=>l.WorkTaskId).ToDictionary(g=>g.Key,g=>(int?)g.First().WorkPersonalGroupId);
        var groupingFacts = view == "list" && (!shared || groupBy != "source") ? await WorkPersonalGrouping.Query(db,tasks,allowed,employeeId.Value,!shared && canViewGroups).ToListAsync(ct) : [];
        var nested = items.Where(child => child.ParentTaskId.HasValue && items.Any(parent => parent.Id == child.ParentTaskId)).ToList();
        var tree = nested.GroupBy(t=>t.ParentTaskId!.Value).ToDictionary(g=>g.Key,g=>(IReadOnlyList<WorkTaskListItem>)g.ToList());
        var nestedIds = nested.Select(t=>t.Id).ToHashSet();
        var displayedItems = view == "list" ? items.Where(t=>!nestedIds.Contains(t.Id)).ToList() : items;
        // Only expose ancestor titles for tasks already authorized by the list query.
        var ancestorPaths = new Dictionary<int, IReadOnlyList<string>>();
        var ancestorKeys = new Dictionary<int, string>();
        if (view == "list" && displayedItems.Any(t => t.ParentTaskId.HasValue))
        {
            var source = WorkWorkspaceAccess.Readable(db, employeeId.Value).Where(t => t.WorkspaceId == null || canReadShared);
            // Expand metadata IDs once; materialize titles only through the readable source.
            // Path construction below stops at any inaccessible intermediate parent.
            var metadata = db.WorkTasks.Where(t => !t.IsArchived);
            var ancestorIds = WorkTaskTreeQuery.Ancestors(metadata, metadata.Where(t => ids.Contains(t.Id)));
            var ancestorRows = await source.AsNoTracking().Where(t => ancestorIds.Contains(t.Id) && !ids.Contains(t.Id))
                .Select(t => new { t.Id, t.Title, t.ParentTaskId }).ToListAsync(ct);
            var ancestors = ancestorRows.ToDictionary(t => t.Id, t => (t.Title, ParentId: t.ParentTaskId));
            foreach (var item in displayedItems)
            {
                var names = new List<string>();
                var keys = new List<int>();
                var visited = new HashSet<int>();
                var parentId = item.ParentTaskId;
                while (parentId is int pid && visited.Add(pid) && ancestors.TryGetValue(pid, out var ancestor))
                {
                    names.Add(ancestor.Title);
                    keys.Add(pid);
                    parentId = ancestor.ParentId;
                }
                names.Reverse();
                if (names.Count > 0) { ancestorPaths[item.Id] = names; ancestorKeys[item.Id] = string.Join("/", keys); }
            }
        }
        ViewData["AncestorPaths"] = ancestorPaths;
        ViewData["AncestorKeys"] = ancestorKeys;
        ViewData["ChildrenByTask"] = tree;
        ViewBag.CreatorFilter = creator; ViewBag.WorkGroupId = workGroupId; ViewBag.AssigneeFilter = assignee; ViewBag.DueFilter = due;
        var displayGroups = view == "list" && (!shared || groupBy != "source") ? WorkPersonalGrouping.Build(groupBy, groupingFacts, items, shared ? [] : groups, tabs, !shared && canReadShared, ancestorPaths) : [];
        if (!shared && view == "list") {
            var displayNames = displayGroups.ToDictionary(g => g.Key, g => g.Name);
            ViewData["PersonalTaskGroupNames"] = groupingFacts.Where(t => ids.Contains(t.Id))
                .ToDictionary(t => t.Id, t => displayNames.GetValueOrDefault(WorkPersonalGrouping.Key(t, groupBy)) ?? "Công việc cá nhân");
        }
        var model = new MyWorkViewModel { GroupBy=groupBy,DisplayGroups=displayGroups,LabelId=labelId,CustomStatusId=customStatusId,FieldId=fieldId,FieldValue=fieldValue,KanbanGroup=kanbanGroup,CalendarBasis=calendarBasis,FromDate=range.From,ToDate=range.To,DatePreset=range.Preset, Tab=tab,ViewMode=view,Keyword=keyword,Status=status,Priority=priority,GroupId=groupId,Sort=sort,
            WorkspaceId=workspaceId,SourceWorkspaceId=sourceWorkspaceId,Workspaces=tabs,SelectedWorkspace=selected,
            Space=shared ? "shared":"personal",SharedSpaceName=selected?.Name,SharedSpaceLabel="Không gian chung",SharedGroups=sharedGroups,
            Tasks=displayedItems,Groups=groups,Counters=counters,Page=page,PageSize=pageSize,Total=total,TabCounts=tabCounts,CalendarDate=calendarDate,CalendarMode=calendarMode,
            PersonalGroupByTask=personalMap,ChildrenByTask=tree };
        return Request.Headers["X-Work-List"] == "1" ? PartialView("Index", model) : View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Create(int? parentTaskId, string space = "personal", int? workspaceId = null, int? workGroupId = null, int? personalGroupId = null, int? sourceChecklistId = null, CancellationToken ct = default)
    {
        var employeeId = await CurrentEmployeeId(ct);
        if (employeeId is null || !await HasPersonalPermission("WorkTasks.Create", employeeId.Value, ct)) return Forbid();
        var workspace = await GetWorkspace(employeeId.Value, workspaceId, ct);
        if (space == "shared" && (workspace is null || !await HasPersonalPermission("WorkTasks.SharedCreate", employeeId.Value, ct))) return Forbid();
        ViewBag.Employees = await SearchAssignableEmployees(employeeId.Value, null, ct, workspaceId);
        ViewBag.Groups = await db.WorkPersonalGroups.AsNoTracking().Where(x => x.EmployeeId == employeeId && !x.IsArchived).OrderBy(x => x.SortOrder).Select(x => new WorkPersonalGroupItem(x.Id, x.Name, x.Color, x.Tasks.Count, x.IsCollapsed, x.SortOrder, x.RowVersion)).ToListAsync(ct);
        ViewBag.SharedGroups = space == "shared" ? await db.WorkGroups.AsNoTracking().Where(x => !x.IsArchived && x.WorkspaceId == workspace!.Id).OrderBy(x => x.Name)
            .Select(x => new WorkGroupItem(x.Id, x.Name, x.Color)).ToListAsync(ct) : [];
        var model = new WorkTaskCreateModel { ParentTaskId = parentTaskId, AssignedToEmployeeId = employeeId.Value, Space = space, WorkspaceId = workspaceId, Privacy=workspace?.Settings.DefaultPrivacy,WorkGroupId=workGroupId,PersonalGroupId=personalGroupId };
        if(parentTaskId.HasValue){
            if(!await CanWorkOnTask(parentTaskId.Value,employeeId.Value,ct))return Forbid();
            var parent=await WorkWorkspaceAccess.Readable(db,employeeId.Value).Include(t=>t.Participants).SingleAsync(t=>t.Id==parentTaskId,ct);
            if(parent.WorkspaceId!=workspaceId)return Forbid();
            ViewBag.ParentTaskTitle=parent.Title;
            if(sourceChecklistId.HasValue){
                if(!await HasPersonalPermission("WorkTasks.Checklist",employeeId.Value,ct))return Forbid();
                var checklist=await db.WorkTaskChecklists.AsNoTracking().SingleOrDefaultAsync(c=>c.Id==sourceChecklistId && c.WorkTaskId==parent.Id && !c.IsArchived,ct);
                if(checklist==null)return NotFound();
                model.SourceChecklistId=checklist.Id;model.ChecklistTaskVersion=Convert.ToBase64String(parent.RowVersion);
                model.Title=checklist.Content.Length>250?checklist.Content[..250]:checklist.Content;
                if(checklist.Content.Length>250)model.Description=checklist.Content;
            }
            try{WorkTaskWorkflowPolicy.StructureChange(parent);}catch(RequestRuleException rule){return BadRequest(rule.Message);}
            model.WorkGroupId=parent.WorkGroupId;model.AssignedToEmployeeId=parent.AssignedToEmployeeId;
            if (space == "personal") model.PersonalGroupId = await db.WorkPersonalGroupTasks.AsNoTracking().Where(x => x.WorkTaskId == parent.Id && x.Group.EmployeeId == employeeId.Value && !x.Group.IsArchived).Select(x => (int?)x.WorkPersonalGroupId).SingleOrDefaultAsync(ct);
            model.Privacy=WorkWorkspaceConfigurationPolicy.EffectivePrivacy(parent);
            model.Collaborators=parent.Participants.Where(p=>p.Role==WorkTaskParticipantRole.Collaborator).Select(p=>p.EmployeeId).ToArray();
            model.Followers=parent.Participants.Where(p=>p.Role==WorkTaskParticipantRole.Follower).Select(p=>p.EmployeeId).ToArray();
        }
        model.RequiresReview=workspace?.Settings.DefaultRequiresReview??false;
        if(sourceChecklistId.HasValue && !parentTaskId.HasValue)return BadRequest("Chọn công việc cha của checklist.");
        await PopulateTaskForm(model,employeeId.Value,ct);
        ViewBag.CanSaveComposerTemplate=await HasPersonalPermission("PersonalWorkTasks.ManageTemplates",employeeId.Value,ct);
        return Request.Headers["X-Work-Modal"] == "1" ? PartialView("Create", model) : View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(WorkTaskCreateModel model, CancellationToken ct)
    {
        var employeeId = await CurrentEmployeeId(ct);
        if (employeeId is null || !await HasPersonalPermission("WorkTasks.Create", employeeId.Value, ct)) return Forbid();
        if (model.RequestId == Guid.Empty) return BadRequest("Thiếu mã yêu cầu tạo công việc.");
        model.StartAt = WorkTaskAutoStartService.InitialStart(model.QuickCreate, model.StartAt, DateTimeOffset.UtcNow);
        var requestCode = "CV-" + model.RequestId.ToString("N").ToUpperInvariant();
        var previous = await WorkWorkspaceAccess.Readable(db, employeeId.Value).Where(t => t.Code == requestCode && t.CreatedByEmployeeId == employeeId && t.WorkspaceId == model.WorkspaceId).Select(t => new { t.Id, t.Title }).SingleOrDefaultAsync(ct);
        if (previous != null) {
            if (!await HasPersonalPermission("WorkTasks.View", employeeId.Value, ct)) return Forbid();
            return Request.Headers["X-Work-Ajax"] == "1" ? Json(new { id = previous.Id, title = previous.Title }) : RedirectToAction(nameof(Details), new { id = previous.Id });
        }
        if (await db.WorkTasks.AnyAsync(t => t.Code == requestCode, ct)) return Conflict("Yêu cầu này đã được xử lý hoặc dữ liệu nguồn đã thay đổi. Hãy tải lại biểu mẫu.");
        WorkTaskChecklist? convertedChecklist=null;
        if(model.SourceChecklistId is int checklistId){
            if(model.ParentTaskId is not int parentId || !await CanWorkOnTask(parentId,employeeId.Value,ct))return Forbid();
            await Editor(employeeId.Value).Load(parentId,"PersonalWorkTasks.Checklist","Checklist",model.ChecklistTaskVersion,ct);
            convertedChecklist=await db.WorkTaskChecklists.SingleOrDefaultAsync(c=>c.Id==checklistId && c.WorkTaskId==parentId && !c.IsArchived,ct);
            if(convertedChecklist==null)return Conflict("Checklist đã được chuyển đổi hoặc lưu trữ. Hãy tải lại.");
        }
        if (model.Space is not ("personal" or "shared")) return BadRequest();
        var workspace = model.Space == "shared" ? await GetWorkspace(employeeId.Value, model.WorkspaceId, ct) : null;
        if (model.Space == "shared" && (workspace is null || !WorkWorkspaceConfigurationPolicy.Allows(workspace,employeeId.Value,"Create") || !await HasPersonalPermission("WorkTasks.SharedCreate", employeeId.Value, ct))) return Forbid();
        if (!ModelState.IsValid) { if (Request.Headers["X-Work-Ajax"]=="1")return BadRequest(new{errors=ModelState.Where(x=>x.Value?.Errors.Count>0).ToDictionary(x=>x.Key,x=>x.Value!.Errors.Select(e=>e.ErrorMessage).ToArray())});await PopulateTaskForm(model,employeeId.Value,ct);return View(model); }
        WorkTaskEditingPolicy.Validate(model);

        if (model.PersonalGroupId is int groupId && !await db.WorkPersonalGroups.AnyAsync(x => x.Id == groupId && x.EmployeeId == employeeId && !x.IsArchived, ct)) return Forbid();
        if (model.Space == "shared" && (model.PersonalGroupId.HasValue || !string.IsNullOrWhiteSpace(model.InitialGroupName))) return BadRequest();
        if (model.WorkGroupId is int sharedGroupId &&
            (workspace is null || !await db.WorkGroups.AnyAsync(x => x.Id == sharedGroupId && !x.IsArchived && x.WorkspaceId == workspace.Id, ct))) return Forbid();
        var assignee = await db.Employees.AsNoTracking().Where(x => x.EmployeeID == model.AssignedToEmployeeId && x.isActive)
            .Select(x => new { x.EmployeeID, x.BranchID, x.DepartmentID }).SingleOrDefaultAsync(ct);
        if (assignee is null) return BadRequest("Người phụ trách không còn hoạt động.");
        if (assignee.EmployeeID != employeeId && !await permissions.AllowsAsync("WorkTasks.Assign",
            new PermissionResource(assignee.EmployeeID, assignee.BranchID, assignee.DepartmentID), ct)) return Forbid();
        if(!model.RequiresReview)model.ReviewerEmployeeId=null;
        if (model.RequiresReview && model.ReviewerEmployeeId is null) model.ReviewerEmployeeId = employeeId;
        if (model.RequiresReview && !await db.Employees.AsNoTracking().AnyAsync(x => x.EmployeeID == model.ReviewerEmployeeId && x.isActive, ct))
            return BadRequest("Người nghiệm thu không hợp lệ.");
        if (model.RequiresReview && model.ReviewerEmployeeId != employeeId)
        {
            var reviewer = await db.Employees.AsNoTracking().Where(x => x.EmployeeID == model.ReviewerEmployeeId)
                .Select(x => new { x.EmployeeID, x.BranchID, x.DepartmentID }).SingleAsync(ct);
            if (!await permissions.AllowsAsync("WorkTasks.Assign", new PermissionResource(reviewer.EmployeeID, reviewer.BranchID, reviewer.DepartmentID), ct)) return Forbid();
        }
        if (!Enum.IsDefined(model.Priority) || model.DueAt < model.StartAt) return BadRequest("Thời gian hoặc mức ưu tiên không hợp lệ.");
        if (model.ParentTaskId is int parent)
        {
            if (!await CanWorkOnTask(parent, employeeId.Value, ct)) return Forbid();
            var parentSource = await db.WorkTasks.Where(t => t.Id == parent).Select(t => new { t.WorkspaceId, t.WorkGroupId }).SingleAsync(ct);
            WorkTaskWorkflowPolicy.StructureChange(await db.WorkTasks.SingleAsync(t=>t.Id==parent,ct));
            if (parentSource.WorkspaceId != model.WorkspaceId || model.WorkGroupId.HasValue && model.WorkGroupId != parentSource.WorkGroupId) return BadRequest("Công việc con phải cùng không gian và nhóm nguồn với công việc cha.");
            model.WorkGroupId = parentSource.WorkGroupId;
            if (model.Space == "personal")
            {
                model.PersonalGroupId = await db.WorkPersonalGroupTasks.AsNoTracking().Where(x => x.WorkTaskId == parent && x.Group.EmployeeId == employeeId.Value && !x.Group.IsArchived).Select(x => (int?)x.WorkPersonalGroupId).SingleOrDefaultAsync(ct);
                model.InitialGroupName = null;
            }
            var ancestorIds = WorkTaskTreeQuery.Ancestors(db.WorkTasks, db.WorkTasks.Where(t => t.Id == parent));
            var ancestry = await db.WorkTasks.AsNoTracking().Where(t => t.Id == parent || ancestorIds.Contains(t.Id))
                .Select(t => new { t.Id, t.ParentTaskId }).ToDictionaryAsync(t => t.Id, ct);
            var current = (int?)parent; var seenParents = new HashSet<int>();
            for (var depth = 0; current.HasValue; depth++)
            {
                if (depth >= 8 || !seenParents.Add(current.Value) || !ancestry.TryGetValue(current.Value, out var ancestor))
                    return BadRequest("Cấu trúc công việc có vòng lặp, thiếu cha hoặc vượt quá độ sâu cho phép.");
                current = ancestor.ParentTaskId;
            }
        }
        WorkTaskPrivacy? privacy=workspace==null ? null : WorkWorkspaceConfigurationPolicy.ForNewTask(workspace.Settings,model.Privacy,
            Request.HasFormContentType && Request.Form.ContainsKey(nameof(model.IsPrivate)) && model.IsPrivate);
        var task = new WorkTask { Code = requestCode, Title = model.Title.Trim(),
            Description = string.IsNullOrWhiteSpace(model.Description) ? null : model.Description.Trim(), ParentTaskId = model.ParentTaskId,
            CreatedByEmployeeId = employeeId.Value, AssignedToEmployeeId = model.AssignedToEmployeeId, BranchId = assignee.BranchID,
            DepartmentId = assignee.DepartmentID, StartAt = model.StartAt, DueAt = model.DueAt, Priority = model.Priority,
            WorkspaceId = model.WorkspaceId, Privacy=privacy, Visibility = privacy==WorkTaskPrivacy.Public ? WorkTaskVisibility.Shared : WorkTaskVisibility.Private,
            WorkGroupId = model.WorkGroupId,
            ProgressMethod=model.ProgressMethod,Weight=model.Weight,RequiresReview = model.RequiresReview, ReviewerEmployeeId = model.ReviewerEmployeeId, CreatedAtUtc = DateTime.UtcNow, UpdatedAtUtc = DateTime.UtcNow };

        if(workspace?.Settings.DefaultRequiresReview==true){task.RequiresReview=true;task.ReviewerEmployeeId??=employeeId;}
        WorkTaskWorkflowPolicy.Snapshot(task,workspace?.Settings);
        await WorkTaskMetadataService.Initialize(db,task,ct);
        WorkTaskEditor.SetParticipants(task,model.Collaborators,model.Followers);
        await Editor(employeeId.Value).ValidateReviewer(task,ct);
        await Editor(employeeId.Value).ValidatePeople(task,workspace,null,ct);
        await Editor(employeeId.Value).ValidateAggregation(task,ct);
        db.WorkTasks.Add(task);
        db.WorkTaskHistories.Add(new WorkTaskHistory { Task = task, ActorEmployeeId = employeeId.Value, Action = "Created",
            AfterJson = JsonSerializer.Serialize(new { task.Title, task.AssignedToEmployeeId, task.DueAt }) });
        await db.SaveChangesAsync(ct);
        if (model.PersonalGroupId is int personalGroupId)
        {
            db.WorkPersonalGroupTasks.Add(new WorkPersonalGroupTask { WorkPersonalGroupId = personalGroupId, WorkTaskId = task.Id });
            await db.SaveChangesAsync(ct);
        }
        if(task.AssignedToEmployeeId!=employeeId.Value)await WorkTaskNotices.Emit(db,permissions,task,[task.AssignedToEmployeeId],WorkNoticeKind.Assigned,"WorkTask.Assigned:"+task.Id,"Bạn được giao công việc",ct);
        await db.SaveChangesAsync(ct);
        if (model.PersonalGroupId is null && !string.IsNullOrWhiteSpace(model.InitialGroupName)) await EnsurePersonalGroupTask(model.InitialGroupName.Trim(), task.Id, employeeId.Value, ct);
        if(convertedChecklist!=null){
            WorkChecklistConversion.Complete(convertedChecklist,task);
            db.WorkTaskHistories.Add(new(){WorkTaskId=model.ParentTaskId!.Value,ActorEmployeeId=employeeId.Value,Action="ChecklistConverted",BeforeJson=JsonSerializer.Serialize(new{ChecklistId=convertedChecklist.Id,convertedChecklist.Content,convertedChecklist.IsCompleted}),AfterJson=JsonSerializer.Serialize(new{IsArchived=true})});
            db.WorkTaskHistories.Add(new(){WorkTaskId=task.Id,ActorEmployeeId=employeeId.Value,Action="ChecklistConverted",AfterJson=JsonSerializer.Serialize(new{SourceChecklistId=convertedChecklist.Id})});
            await db.SaveChangesAsync(ct);
        }
        try{await SaveDraftTree(model,task,employeeId.Value,ct);}
        catch(RequestRuleException error){return BadRequest(new{errors=new Dictionary<string,string[]>{{"DraftTreeJson",[error.Message]}},tab=error.Data["ComposerTab"]??"items",nodeKey=error.Data["ComposerNode"]});}
        TempData["Success"] = "Đã tạo công việc.";
        if (Request.Headers["X-Work-Ajax"] == "1") return Json(new { id = task.Id, title = task.Title });
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> SearchEmployees(string? q, int? workspaceId, CancellationToken ct)
    {
        var employeeId = await CurrentEmployeeId(ct);
        if (employeeId is null || !await HasPersonalPermission("WorkTasks.Create", employeeId.Value, ct) && !await HasPersonalPermission("PersonalWorkTasks.Edit",employeeId.Value,ct)) return Forbid();
        return Json(await SearchAssignableEmployees(employeeId.Value, q, ct, workspaceId));
    }

    [HttpGet]
    public Task<IActionResult> Details(int id,CancellationToken ct)=>RenderDetails(id,ct);
    private async Task<IActionResult> RenderDetails(int id,CancellationToken ct)
    {
        if (_managedScope?.SystemWorkObserver == true) return await RenderObservedDetails(id, ct);
        var employeeId = await CurrentEmployeeId(ct);
        if (employeeId is null) return Forbid();
        if (_managedScope==null ? !await CanAccessTask(id,employeeId.Value,ct) : !await DetailReadable(employeeId.Value).AnyAsync(t=>t.Id==id,ct)) return Forbid();
        if(_managedScope==null) await new WorkTaskAutoStartService(db).StartDue(employeeId.Value, ct, id);
        var task = await DetailReadable(employeeId.Value).AsNoTracking().Include(x => x.Checklists.Where(c=>!c.IsArchived)).Include(x => x.Comments).ThenInclude(x => x.Employee)
            .Include(x => x.History).ThenInclude(x => x.ActorEmployee).Include(x => x.Reviews).Include(x => x.Attachments.Where(a=>!a.IsArchived)).ThenInclude(x => x.UploadedByEmployee).Include(x => x.Participants).ThenInclude(x => x.Employee)
            .Include(x => x.AssignedToEmployee).Include(x => x.CreatedByEmployee).Include(x => x.Project).Include(x => x.Group).AsSplitQuery()
            .SingleOrDefaultAsync(x => x.Id == id, ct);
        if (task is null) return NotFound();
        task.ProgressLogs = await db.WorkTaskProgressLogs.AsNoTracking().Where(x => x.WorkTaskId == id).Include(x => x.Employee).OrderByDescending(x => x.CreatedAtUtc).ThenByDescending(x => x.Id).ToListAsync(ct);
        var canReadSharedChildren = _managedScope!=null || await HasPersonalPermission("WorkTasks.SharedView", employeeId.Value, ct);
        var childSource = DetailReadable(employeeId.Value).Where(t => t.WorkspaceId == null || canReadSharedChildren);
        // Keep the relationship ACL on materialization instead of repeating its joins
        // at all eight metadata levels. Attach cannot cross an inaccessible parent.
        var descendantIds = WorkTaskTreeQuery.Descendants(db.WorkTasks.Where(t => !t.IsArchived), id);
        var descendants = await childSource.AsNoTracking().Where(t => descendantIds.Contains(t.Id) && t.Id != id)
            .Include(t => t.AssignedToEmployee).Include(t => t.CreatedByEmployee).ToListAsync(ct);
        var byParent = descendants.ToLookup(t => t.ParentTaskId);
        var visited = new HashSet<int> { id };
        void Attach(WorkTask parent) {
            parent.Children = byParent[parent.Id].Where(t => visited.Add(t.Id)).ToList();
            foreach (var child in parent.Children) Attach(child);
        }
        Attach(task);
        ViewBag.ChildCanProgress = await HasPersonalPermission("WorkTasks.Progress", employeeId.Value, ct);
        ViewBag.ChildCanReview = await HasPersonalPermission("WorkTasks.Review", employeeId.Value, ct);
        ViewData["ChildArchivedSources"] = (await db.WorkWorkspaces.AsNoTracking().Where(w => w.IsArchived).Select(w => w.Id).ToListAsync(ct)).ToHashSet();
        ViewBag.PersonalGroups = await db.WorkPersonalGroups.AsNoTracking().Where(x => x.EmployeeId == employeeId && !x.IsArchived)
            .OrderBy(x => x.SortOrder).ThenBy(x => x.Name).Select(x => new WorkPersonalGroupItem(x.Id, x.Name, x.Color, x.Tasks.Count, x.IsCollapsed, x.SortOrder, x.RowVersion)).ToListAsync(ct);
        ViewBag.CanProgress = task.AssignedToEmployeeId == employeeId && task.ProgressMethod == WorkTaskProgressMethod.Manual &&
            task.Status is not (WorkTaskStatus.Completed or WorkTaskStatus.Cancelled or WorkTaskStatus.PendingReview) &&
            await HasPersonalPermission("WorkTasks.Progress", employeeId.Value, ct);
        var canWork = task.AssignedToEmployeeId == employeeId || task.CreatedByEmployeeId == employeeId ||
            task.Participants.Any(x => x.EmployeeId == employeeId && x.Role == WorkTaskParticipantRole.Collaborator);
        ViewBag.CanChecklist = canWork && await HasPersonalPermission("WorkTasks.Checklist", employeeId.Value, ct);
        ViewBag.CanComment = canWork && await HasPersonalPermission("WorkTasks.Comment", employeeId.Value, ct);
        ViewBag.CanGroup = await HasPersonalPermission("WorkTasks.Groups", employeeId.Value, ct);
        ViewBag.CurrentPersonalGroupId = await db.WorkPersonalGroupTasks.AsNoTracking().Where(x => x.WorkTaskId == id && x.Group.EmployeeId == employeeId && !x.Group.IsArchived).Select(x => (int?)x.WorkPersonalGroupId).SingleOrDefaultAsync(ct);
        ViewBag.CanCreateChild = canWork && await HasPersonalPermission("WorkTasks.Create", employeeId.Value, ct);
        ViewBag.CanReview = task.Status == WorkTaskStatus.PendingReview && task.ReviewerEmployeeId == employeeId &&
            await HasPersonalPermission("WorkTasks.Review", employeeId.Value, ct);
        ViewBag.CanAct = task.AssignedToEmployeeId == employeeId;
        ViewBag.CanCancel = task.CreatedByEmployeeId == employeeId;
        ViewBag.CanDelete = WorkTaskAccess.CanDeletePersonal(employeeId, task.CreatedByEmployeeId);
        ViewBag.CanAttach = canWork && await HasPersonalPermission("WorkTasks.Attach", employeeId.Value, ct);
        ViewBag.CanDownload = await HasPersonalPermission("WorkTasks.Download", employeeId.Value, ct);
        if(task.WorkspaceId.HasValue){
            var source=await GetWorkspace(employeeId.Value,task.WorkspaceId,ct);
            if(source==null)return Forbid();
            foreach(var item in new[]{("CanComment","Comment"),("CanAttach","Attach"),("CanDownload","Download"),("CanDelete","Delete"),("CanCreateChild","Create")})
                if(!WorkWorkspaceConfigurationPolicy.Allows(source,employeeId.Value,item.Item2))ViewData[item.Item1]=false;
        }
        if (task.WorkspaceId.HasValue && await db.WorkWorkspaces.AnyAsync(w => w.Id == task.WorkspaceId && w.IsArchived, ct))
            foreach (var key in new[] { "CanProgress", "CanChecklist", "CanComment", "CanCreateChild", "CanReview", "CanAct", "CanCancel", "CanDelete", "CanAttach" }) ViewData[key] = false;
        var editingSource=await GetWorkspace(employeeId.Value,task.WorkspaceId,ct);
        ViewBag.CanEditTask=await HasPersonalPermission("PersonalWorkTasks.Edit",employeeId.Value,ct) && WorkTaskEditingPolicy.CanEdit(task,employeeId.Value,editingSource);
        ViewBag.CanMoveTaskSpace=ViewBag.CanEditTask is true && await HasPersonalPermission("PersonalWorkTasks.Create",employeeId.Value,ct) && task.ParentTaskId==null && WorkTaskEditingPolicy.CanOrganize(task,employeeId.Value,editingSource) && await HasPersonalPermission("PersonalWorkTasks.MoveSpace",employeeId.Value,ct);
        ViewBag.TaskWorkspaceVersion=editingSource==null?"":Convert.ToBase64String(editingSource.RowVersion);
        ViewBag.SourceTaskGroups=await db.WorkGroups.AsNoTracking().Where(g=>g.WorkspaceId==task.WorkspaceId && task.WorkspaceId!=null && !g.IsArchived).Select(g=>new WorkGroupItem(g.Id,g.Name,g.Color)).ToListAsync(ct);
        ViewBag.CanMoveTaskGroup=editingSource!=null && WorkWorkspaceConfigurationPolicy.Allows(editingSource,employeeId.Value,"MoveTask") && await HasPersonalPermission("PersonalWorkspaces.MoveTask",employeeId.Value,ct) && task.ParentTaskId==null && (canWork || WorkWorkspaceAccess.CanManage(editingSource,employeeId.Value));
        ViewBag.TaskDestinations=(await CreatableTaskSpaces(employeeId.Value,ct)).Where(w=>w.Id!=task.WorkspaceId).ToList();
        ViewBag.CurrentEmployeeId=employeeId.Value;
        await WorkflowDetails(task,employeeId.Value,ct);
        await MetadataDetails(task,employeeId.Value,ct);
        await StructuredReportDetails(task,employeeId.Value,ct);
        ViewBag.ArchivedChecklists=ViewBag.CanChecklist is true?await db.WorkTaskChecklists.AsNoTracking().Where(c=>c.WorkTaskId==task.Id && c.IsArchived).ToListAsync(ct):new List<WorkTaskChecklist>();
        ViewBag.ArchivedAttachments=ViewBag.CanAttach is true?await db.WorkTaskAttachments.AsNoTracking().Where(a=>a.WorkTaskId==task.Id && a.IsArchived && (a.UploadedByEmployeeId==employeeId || task.CreatedByEmployeeId==employeeId)).ToListAsync(ct):new List<WorkTaskAttachment>();
        ViewBag.CanCopyTask=await HasPersonalPermission("PersonalWorkTasks.Create",employeeId.Value,ct);
        await ManagedDetailCapabilities(task,employeeId.Value,ct);
        if(_managedScope!=null)return PartialView("/Views/MyWork/Details.cshtml",task);
        return Request.Headers["X-Work-Panel"] == "1" ? PartialView("Details", task) : View(task);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> UploadAttachment(int taskId, IFormFile? file, string rowVersion, CancellationToken ct)
    {
        var employeeId = await CurrentEmployeeId(ct);
        if (employeeId is null || !await CanWorkOnTask(taskId, employeeId.Value, ct) || !await HasPersonalPermission("WorkTasks.Attach", employeeId.Value, ct)) return Forbid();
        await Editor(employeeId.Value).Load(taskId,"PersonalWorkTasks.Attach","Attach",rowVersion,ct);
        if (file is null || file.Length is <= 0 or > 10_485_760) return BadRequest("Tệp phải có dung lượng từ 1 byte đến 10 MB.");
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".jpg", ".jpeg", ".png", ".txt" };
        if (!allowed.Contains(extension)) return BadRequest("Loại tệp không được phép.");
        var storage = Path.Combine(environment.ContentRootPath, "PrivateUploads", "WorkTasks");
        Directory.CreateDirectory(storage);
        var storedName = Guid.NewGuid().ToString("N") + extension;
        var path = Path.Combine(storage, storedName);
        var created=false;
        HttpContext.Items["WorkTaskUploadRollback"]=(Action)(()=>{try{if(created && System.IO.File.Exists(path))System.IO.File.Delete(path);}catch(IOException){}catch(UnauthorizedAccessException){}});
        try
        {
            await using (var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None)){created=true;await file.CopyToAsync(output, ct);}
            db.WorkTaskAttachments.Add(new WorkTaskAttachment { WorkTaskId = taskId, UploadedByEmployeeId = employeeId.Value,
                OriginalName = Path.GetFileName(file.FileName)[..Math.Min(Path.GetFileName(file.FileName).Length, 255)],
                StoredName = storedName, ContentType = file.ContentType[..Math.Min(file.ContentType.Length, 120)], Size = file.Length });
            db.WorkTaskHistories.Add(new WorkTaskHistory { WorkTaskId = taskId, ActorEmployeeId = employeeId.Value, Action = "AttachmentAdded" });
            await db.SaveChangesAsync(ct);
        }
        catch { if (created && System.IO.File.Exists(path)) System.IO.File.Delete(path); throw; }
        return RedirectToAction(nameof(Details), new { id = taskId });
    }

    [HttpGet]
    public async Task<IActionResult> DownloadAttachment(long id, CancellationToken ct)
    {
        var attachment = await db.WorkTaskAttachments.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && !x.IsArchived, ct);
        if (attachment is null) return NotFound();
        var employeeId = await CurrentEmployeeId(ct);
        if (employeeId is null || !await CanAccessTask(attachment.WorkTaskId, employeeId.Value, ct) || !await HasPersonalPermission("WorkTasks.Download", employeeId.Value, ct)) return Forbid();
        if (!System.Text.RegularExpressions.Regex.IsMatch(attachment.StoredName, "^[a-f0-9]{32}\\.(pdf|doc|docx|xls|xlsx|ppt|pptx|jpg|jpeg|png|txt)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase)) return NotFound();
        var path = Path.Combine(environment.ContentRootPath, "PrivateUploads", "WorkTasks", attachment.StoredName);
        if (!System.IO.File.Exists(path)) return NotFound();
        return PhysicalFile(path, attachment.ContentType, attachment.OriginalName);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteTask(int id, string rowVersion, CancellationToken ct)
    {
        var employeeId = await CurrentEmployeeId(ct);
        var task = await db.WorkTasks.SingleOrDefaultAsync(x => x.Id == id && !x.IsArchived, ct);
        if (task is null) return NotFound();
        if (!WorkTaskAccess.CanDeletePersonal(employeeId, task.CreatedByEmployeeId)) return Forbid();
        await Editor(employeeId!.Value).Load(id,"PersonalWorkTasks.Delete","Delete",rowVersion,ct);
        if (await db.WorkTasks.AnyAsync(x => x.ParentTaskId == id && !x.IsArchived, ct))
            return BadRequest("Hãy xóa các công việc con trước khi xóa công việc cha.");

        await Editor(employeeId!.Value).ArchiveGuard(task,ct);
        task.IsArchived = true;
        task.UpdatedAtUtc = DateTime.UtcNow;
        if (employeeId is int actor)
            db.WorkTaskHistories.Add(new WorkTaskHistory { WorkTaskId = id, ActorEmployeeId = actor, Action = "Deleted" });
        db.AuditLogs.Add(new AuditLog { EmployeeID = employeeId, UserID = UserId,
            UserName = User.Identity?.Name, Action = "Delete", EntityName = "WorkTask", EntityID = id.ToString(),
            Description = "Lưu trữ công việc sau thao tác xóa.", CreatedAt = DateTime.UtcNow });

        await db.SaveChangesAsync(ct);
        if (Request.Headers["X-Work-Ajax"] == "1") return Ok(new { id });
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangeStatus(WorkTaskStatusModel model, CancellationToken ct)
    {
        var employeeId = await CurrentEmployeeId(ct);
        if (employeeId is null || !await CanAccessTask(model.Id, employeeId.Value, ct)) return Forbid();
        var task = await db.WorkTasks.SingleOrDefaultAsync(x => x.Id == model.Id && !x.IsArchived, ct);
        if (task is null) return NotFound();
        if(model.RowVersion!=Convert.ToBase64String(task.RowVersion))return Conflict("Công việc đã thay đổi. Hãy tải lại.");
        await Editor(employeeId.Value).Load(task.Id,task.Status==WorkTaskStatus.PendingReview?"PersonalWorkTasks.Review":"PersonalWorkTasks.Progress","Status",model.RowVersion,ct);
        if (!ModelState.IsValid || !Enum.IsDefined(model.Status)) return BadRequest();
        if(model.CustomStatusId is int customId && !await db.WorkWorkspaceStatuses.AnyAsync(s=>s.Id==customId && s.WorkspaceId==task.WorkspaceId && !s.IsArchived && s.Status==model.Status,ct))return BadRequest("Trạng thái tùy chỉnh không hợp lệ trong nguồn công việc.");
        if(task.Status==model.Status){
            WorkTaskWorkflowPolicy.StructureChange(task);WorkTaskWorkflowPolicy.Accepted(task);await Editor(employeeId.Value).NoOpenRequests(task.Id,ct);
            if(task.AssignedToEmployeeId!=employeeId || task.CustomStatusId==model.CustomStatusId)return Forbid();
            var previous=task.CustomStatusId;task.CustomStatusId=model.CustomStatusId;task.UpdatedAtUtc=DateTime.UtcNow;
            Editor(employeeId.Value).History(task,"CustomStatusChanged",new{CustomStatusId=previous},new{task.CustomStatusId});
            await db.SaveChangesAsync(ct);return TaskMutationResult(task.Id);
        }
        if (model.Status is WorkTaskStatus.Completed or WorkTaskStatus.PendingReview)
        {
            await WorkTaskReportService.ValidateCompletion(db,task.Id,ct,employeeId.Value);
            var remainingChecklist = await db.WorkTaskChecklists.CountAsync(c => c.WorkTaskId == task.Id && !c.IsArchived && !c.IsCompleted, ct);
            if (remainingChecklist > 0)
                return BadRequest($"Chưa thể hoàn thành công việc: còn {remainingChecklist} mục checklist chưa hoàn thành. Vui lòng hoàn thành toàn bộ checklist trước khi tiếp tục.");
        }
        await WorkTaskMetadataService.GuardTransition(db,task,model.Status,ct);
        WorkTaskWorkflowPolicy.Transition(task,employeeId.Value,model.Status,model.Note,model.Rating,
            await db.WorkTaskChecklists.AnyAsync(c=>c.WorkTaskId==task.Id && !c.IsArchived && !c.IsCompleted,ct),
            await db.WorkTasks.AnyAsync(c=>c.ParentTaskId==task.Id && !c.IsArchived && c.Status!=WorkTaskStatus.Completed && c.Status!=WorkTaskStatus.Cancelled,ct),
            await Workflow(employeeId.Value).Pending(task.Id,ct));
        WorkTaskWorkflowPolicy.ReviewRecords(task.Status,model.Status,await db.WorkTaskReviews.CountAsync(r=>r.WorkTaskId==task.Id && r.ReviewedAtUtc==null,ct));
        var old = task.Status; task.Status = model.Status; task.CustomStatusId=model.CustomStatusId; task.UpdatedAtUtc = DateTime.UtcNow;
        if (model.Status == WorkTaskStatus.PendingReview)
            db.WorkTaskReviews.Add(new WorkTaskReview { WorkTaskId = task.Id, SubmittedByEmployeeId = employeeId.Value });
        if (old == WorkTaskStatus.PendingReview)
        {
            var review = await db.WorkTaskReviews.Where(x => x.WorkTaskId == task.Id && x.ReviewedAtUtc == null)
                .OrderByDescending(x => x.Id).FirstOrDefaultAsync(ct);
            if (review is null) return BadRequest("Không tìm thấy yêu cầu nghiệm thu.");
            review.Accepted = model.Status == WorkTaskStatus.Completed;
            review.ReviewedByEmployeeId = employeeId;
            review.ReviewedAtUtc = DateTime.UtcNow;
            review.Comment = model.Note;review.Rating=model.Rating;
        }
        task.BlockReason = model.Status == WorkTaskStatus.Blocked ? model.Note : task.BlockReason;
        task.CancellationReason = model.Status == WorkTaskStatus.Cancelled ? model.Note : task.CancellationReason;
        if (model.Status == WorkTaskStatus.Completed) { task.Progress = 100; task.CompletedAt = DateTime.UtcNow; task.CompletedDueAt=task.DueAt; }
        db.WorkTaskHistories.Add(new WorkTaskHistory { WorkTaskId = task.Id, ActorEmployeeId = employeeId.Value, Action = "StatusChanged",
            BeforeJson = JsonSerializer.Serialize(new { Status = old }), AfterJson = JsonSerializer.Serialize(new { Status = task.Status,task.CompletedAt,task.CompletedDueAt,task.Progress,task.AcceptanceState }), Note = model.Note });
        await db.SaveChangesAsync(ct);

        await db.SaveChangesAsync(ct);
        await Workflow(employeeId.Value).StatusNotice(task,old,ct);
        if (Request.Headers["X-Work-Ajax"] == "1") return Ok(new { id = task.Id, status = task.Status.ToString() });
        return RedirectToAction(nameof(Details), new { id = task.Id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateProgress(WorkTaskProgressModel model, CancellationToken ct)
    {
        var employeeId = await CurrentEmployeeId(ct);
        if (employeeId is null || !await CanAccessTask(model.Id, employeeId.Value, ct)) return Forbid();
        var task = await db.WorkTasks.SingleOrDefaultAsync(x => x.Id == model.Id, ct);
        if (task is null) return NotFound();
        if(model.RowVersion!=Convert.ToBase64String(task.RowVersion))return Conflict("Công việc đã thay đổi. Hãy tải lại.");
        if (!ModelState.IsValid || task.ProgressMethod != WorkTaskProgressMethod.Manual || task.Status is WorkTaskStatus.Completed or WorkTaskStatus.Cancelled or WorkTaskStatus.PendingReview) return BadRequest();
        await Editor(employeeId.Value).Load(task.Id,"PersonalWorkTasks.Progress","Progress",model.RowVersion,ct);
        if (!await HasPersonalPermission("WorkTasks.Progress", employeeId.Value, ct) || task.AssignedToEmployeeId != employeeId) return Forbid();
        WorkTaskWorkflowPolicy.Accepted(task);
        if(model.Progress>0)await WorkTaskMetadataService.GuardTransition(db,task,WorkTaskStatus.InProgress,ct);
        var old = task.Progress; task.Progress = model.Progress; task.UpdatedAtUtc = DateTime.UtcNow;
        if (task.Status == WorkTaskStatus.Todo && model.Progress > 0) { task.Status = WorkTaskStatus.InProgress; task.CustomStatusId=null; }
        db.WorkTaskProgressLogs.Add(new WorkTaskProgressLog { WorkTaskId = task.Id, EmployeeId = employeeId.Value, OldProgress = old, NewProgress = model.Progress, Report = model.Report, BlockReason = model.BlockReason });
        db.WorkTaskHistories.Add(new WorkTaskHistory { WorkTaskId = task.Id, ActorEmployeeId = employeeId.Value, Action = "ProgressUpdated", Note = model.Report });

        await db.SaveChangesAsync(ct);
        return RedirectToAction(nameof(Details), new { id = task.Id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleChecklist(int id, string rowVersion, CancellationToken ct)
    {
        var item = await db.WorkTaskChecklists.SingleOrDefaultAsync(x => x.Id == id && !x.IsArchived, ct);
        if (item is null) return NotFound();
        var employeeId = await CurrentEmployeeId(ct);
        if (employeeId is null || !await CanWorkOnTask(item.WorkTaskId, employeeId.Value, ct) || !await HasPersonalPermission("WorkTasks.Checklist", employeeId.Value, ct)) return Forbid();
        await Editor(employeeId.Value).Load(item.WorkTaskId,"PersonalWorkTasks.Checklist","Checklist",rowVersion,ct);
        WorkTaskWorkflowPolicy.StructureChange(await db.WorkTasks.SingleAsync(t=>t.Id==item.WorkTaskId,ct));
        item.IsCompleted = !item.IsCompleted;
        item.CompletedByEmployeeId = item.IsCompleted ? employeeId : null;
        item.CompletedAtUtc = item.IsCompleted ? DateTime.UtcNow : null;
        db.WorkTaskHistories.Add(new WorkTaskHistory { WorkTaskId = item.WorkTaskId, ActorEmployeeId = employeeId.Value, Action = "ChecklistUpdated", Note = item.Content });
        await db.SaveChangesAsync(ct);
        return RedirectToAction(nameof(Details), new { id = item.WorkTaskId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SubmitResult(int id, string? result, string rowVersion, CancellationToken ct)
    {
        var employeeId = await CurrentEmployeeId(ct);
        var task = await db.WorkTasks.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (task is null) return NotFound();
        if (employeeId is null || task.AssignedToEmployeeId != employeeId || !await CanAccessTask(id, employeeId.Value, ct)) return Forbid();
        await Editor(employeeId.Value).Load(id,"PersonalWorkTasks.SubmitResult","SubmitResult",rowVersion,ct);
        if (task.Status != WorkTaskStatus.InProgress || result?.Length > 4000) return BadRequest();
        if(task.RequiresReview && string.IsNullOrWhiteSpace(result))return BadRequest("Nhập kết quả thực hiện trước khi gửi nghiệm thu.");
        WorkTaskWorkflowPolicy.Accepted(task);
        task.Result = string.IsNullOrWhiteSpace(result)?null:result.Trim(); task.UpdatedAtUtc = DateTime.UtcNow;
        db.WorkTaskHistories.Add(new WorkTaskHistory { WorkTaskId = id, ActorEmployeeId = employeeId.Value, Action = "ResultUpdated" });
        await db.SaveChangesAsync(ct);
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AddChecklist(WorkChecklistModel model, CancellationToken ct)
    {
        var employeeId = await CurrentEmployeeId(ct);
        if (employeeId is null || !await CanWorkOnTask(model.TaskId, employeeId.Value, ct)) return Forbid();
        if (!await HasPersonalPermission("WorkTasks.Checklist", employeeId.Value, ct)) return Forbid();
        if (!ModelState.IsValid) return BadRequest(ModelState);
        await Editor(employeeId.Value).Load(model.TaskId,"PersonalWorkTasks.Checklist","Checklist",model.RowVersion,ct);
        if(string.IsNullOrWhiteSpace(model.Content))return BadRequest("Nội dung checklist không được để trống.");
        WorkTaskWorkflowPolicy.StructureChange(await db.WorkTasks.SingleAsync(t=>t.Id==model.TaskId,ct));
        db.WorkTaskChecklists.Add(new WorkTaskChecklist { WorkTaskId = model.TaskId, Content = model.Content.Trim(), SortOrder = await db.WorkTaskChecklists.CountAsync(x => x.WorkTaskId == model.TaskId, ct) });
        await db.SaveChangesAsync(ct); return RedirectToAction(nameof(Details), new { id = model.TaskId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AddComment(WorkCommentModel model, CancellationToken ct)
    {
        var employeeId = await CurrentEmployeeId(ct);
        if (employeeId is null || !await CanWorkOnTask(model.TaskId, employeeId.Value, ct)) return Forbid();
        if (!await HasPersonalPermission("WorkTasks.Comment", employeeId.Value, ct)) return Forbid();
        if (!ModelState.IsValid) return BadRequest(ModelState);
        if (model.ParentCommentId.HasValue && !await db.WorkTaskComments.AnyAsync(x => x.Id == model.ParentCommentId && x.WorkTaskId == model.TaskId && !x.IsHidden, ct)) return BadRequest();
        await Editor(employeeId.Value).Load(model.TaskId,"PersonalWorkTasks.Comment","Comment",model.RowVersion,ct);
        await AddTaskComment(model,employeeId.Value,ct);return RedirectToAction(nameof(Details),new{id=model.TaskId});
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult CreateSharedGroup(WorkPersonalGroupModel model, CancellationToken ct) => BadRequest("Dùng chức năng nhóm của không gian đã chọn.");

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateGroup(WorkPersonalGroupModel model, CancellationToken ct)
    {
        var employeeId = await CurrentEmployeeId(ct);
        if (employeeId is null || !await HasPersonalPermission("PersonalWorkGroups.Create", employeeId.Value, ct)) return Forbid();
        if (!ModelState.IsValid) return RedirectToAction(nameof(Index));
        if (await db.WorkPersonalGroups.AnyAsync(g => g.EmployeeId == employeeId && g.Name == model.Name.Trim(), ct))
            return BadRequest("Tên nhóm cá nhân đã tồn tại.");
        var order = await db.WorkPersonalGroups.Where(x => x.EmployeeId == employeeId).Select(x => (int?)x.SortOrder).MaxAsync(ct) ?? -1;
        var createdGroup=new WorkPersonalGroup { EmployeeId = employeeId.Value, Name = model.Name.Trim(), Color = model.Color, SortOrder = order + 1 };
        db.WorkPersonalGroups.Add(createdGroup);
        await db.SaveChangesAsync(ct);
        db.AuditLogs.Add(new(){EmployeeID=employeeId,UserID=UserId,EntityName="WorkPersonalGroup",EntityID=createdGroup.Id.ToString(),Action="Create",NewValues=JsonSerializer.Serialize(new{createdGroup.Name,createdGroup.Color,createdGroup.SortOrder})});
        await db.SaveChangesAsync(ct);
        if (Request.Headers["X-Work-Ajax"] == "1") return Json(new { id = createdGroup.Id, rowVersion = Convert.ToBase64String(createdGroup.RowVersion) });
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateGroup(int id, WorkPersonalGroupModel model, int sortOrder, bool isCollapsed, bool archive, string rowVersion, CancellationToken ct)
    {
        var employeeId = await CurrentEmployeeId(ct);
        if (employeeId is null || !await HasPersonalPermission("PersonalWorkGroups.Edit", employeeId.Value, ct)) return Forbid();
        if (!ModelState.IsValid || sortOrder < 0 || sortOrder > 100000) return BadRequest(ModelState);
        var group = await db.WorkPersonalGroups.SingleOrDefaultAsync(x => x.Id == id && x.EmployeeId == employeeId && !x.IsArchived, ct);
        if (group is null) return NotFound();
        if (rowVersion != Convert.ToBase64String(group.RowVersion)) return Conflict("Nhóm đã thay đổi, hãy tải lại.");
        if(archive && !await HasPersonalPermission("PersonalWorkGroups.Delete",employeeId.Value,ct))return Forbid();
        var before=JsonSerializer.Serialize(new{group.Name,group.Color,group.SortOrder,group.IsCollapsed,group.IsArchived});
        group.Name = model.Name.Trim(); group.Color = model.Color; group.SortOrder = sortOrder;
        group.IsCollapsed = isCollapsed; group.IsArchived = archive;
        db.AuditLogs.Add(new(){EmployeeID=employeeId,UserID=UserId,EntityName="WorkPersonalGroup",EntityID=id.ToString(),Action="Update",OldValues=before,NewValues=JsonSerializer.Serialize(new{group.Name,group.Color,group.SortOrder,group.IsCollapsed,group.IsArchived})});
        await db.SaveChangesAsync(ct);
        if (Request.Headers["X-Work-Ajax"] == "1") return Json(new { id = group.Id, rowVersion = Convert.ToBase64String(group.RowVersion) });
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MoveToGroup(int taskId, int? groupId, CancellationToken ct)
    {
        var employeeId = await CurrentEmployeeId(ct);
        if (employeeId is null || !await HasPersonalPermission("PersonalWorkGroups.Edit", employeeId.Value, ct) ||
            !await CanAccessTask(taskId, employeeId.Value, ct)) return Forbid();
        if (groupId.HasValue && !await db.WorkPersonalGroups.AnyAsync(x => x.Id == groupId && x.EmployeeId == employeeId && !x.IsArchived, ct)) return BadRequest();
        var existing = await db.WorkPersonalGroupTasks.Where(x => x.WorkTaskId == taskId && x.Group.EmployeeId == employeeId).ToListAsync(ct);
        db.WorkPersonalGroupTasks.RemoveRange(existing.Where(x=>x.WorkPersonalGroupId!=groupId));
        if (groupId.HasValue && !existing.Any(x=>x.WorkPersonalGroupId==groupId))
            db.WorkPersonalGroupTasks.Add(new WorkPersonalGroupTask { WorkTaskId = taskId, WorkPersonalGroupId = groupId.Value });
        await db.SaveChangesAsync(ct);
        return RedirectToAction(nameof(Details), new { id = taskId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteGroup(int id, string rowVersion, CancellationToken ct)
    {
        var employeeId = await CurrentEmployeeId(ct);
        if (employeeId is null || !await HasPersonalPermission("PersonalWorkGroups.Delete", employeeId.Value, ct)) return Forbid();
        var group = await db.WorkPersonalGroups.SingleOrDefaultAsync(x => x.Id == id && x.EmployeeId == employeeId, ct);
        if (group is null) return NotFound();
        if (rowVersion != Convert.ToBase64String(group.RowVersion)) return Conflict("Nhóm đã thay đổi, hãy tải lại.");
        group.IsArchived = true;
        db.AuditLogs.Add(new(){EmployeeID=employeeId,UserID=UserId,EntityName="WorkPersonalGroup",EntityID=id.ToString(),Action="Archive",OldValues="{\"IsArchived\":false}",NewValues="{\"IsArchived\":true}"});
        await db.SaveChangesAsync(ct);
        return RedirectToAction(nameof(Index));
    }

    private Task<WorkWorkspace?> GetWorkspace(int employeeId, int? workspaceId, CancellationToken ct) =>
        WorkWorkspaceAccess.Memberships(db, employeeId).Include(w=>w.Members).Include(w=>w.Settings).SingleOrDefaultAsync(w=>w.Id==workspaceId,ct);
    private Task<bool> CanWorkOnTask(int taskId, int employeeId, CancellationToken ct) =>
        WorkWorkspaceAccess.Writable(db, employeeId).AnyAsync(t=>t.Id==taskId && (t.CreatedByEmployeeId==employeeId || t.AssignedToEmployeeId==employeeId || t.Participants.Any(p=>p.EmployeeId==employeeId && p.Role==WorkTaskParticipantRole.Collaborator)),ct);
    private Task<int?> CurrentEmployeeId(CancellationToken ct) => PersonalSpaceAccess.EmployeeIdAsync(db,User,ct);
    private async Task<bool> HasPersonalPermission(string code,int employeeId,CancellationToken ct) {
        if(UserId is null) return false;
        var scope=await permissions.GetScopeAsync(UserId,code,ct);
        return scope is not null && scope.Allows(employeeId,scope.OwnBranchId,scope.OwnDepartmentId,employeeId);
    }
    private Task<bool> CanAccessTask(int taskId,int employeeId,CancellationToken ct) => WorkWorkspaceAccess.Readable(db,employeeId).AnyAsync(t=>t.Id==taskId,ct);

    private async Task EnsurePersonalGroupTask(string name, int taskId, int employeeId, CancellationToken ct)
    {
        var group = await db.WorkPersonalGroups.SingleOrDefaultAsync(x => x.EmployeeId == employeeId && x.Name == name && !x.IsArchived, ct);
        if (group is null) { group = new WorkPersonalGroup { EmployeeId = employeeId, Name = name }; db.WorkPersonalGroups.Add(group); await db.SaveChangesAsync(ct); }
        if (!await db.WorkPersonalGroupTasks.AnyAsync(x => x.WorkPersonalGroupId == group.Id && x.WorkTaskId == taskId, ct))
            db.WorkPersonalGroupTasks.Add(new WorkPersonalGroupTask { WorkPersonalGroupId = group.Id, WorkTaskId = taskId });
        await db.SaveChangesAsync(ct);
    }

    private async Task<List<WorkEmployeeLookup>> SearchAssignableEmployees(int employeeId, string? search, CancellationToken ct, int? workspaceId = null)
    {
        var scope = UserId is null ? null : await permissions.GetScopeAsync(UserId, "WorkTasks.Assign", ct);
        var query = db.Employees.AsNoTracking().Where(x => x.isActive && db.Users.Any(u=>u.EmployeeID==x.EmployeeID && u.isActive && (u.LockoutEnd==null || u.LockoutEnd<=DateTimeOffset.UtcNow)) && (x.EmployeeID == employeeId ||
            scope != null && (scope.Company || x.BranchID.HasValue && scope.BranchIds.Contains(x.BranchID.Value) ||
                x.DepartmentID.HasValue && scope.DepartmentIds.Contains(x.DepartmentID.Value))));
        if(workspaceId.HasValue) {
            var source = await GetWorkspace(employeeId,workspaceId,ct);
            if(source == null) return [];
            var memberIds = source.Members.Where(m=>m.IsActive).Select(m=>m.EmployeeId).Append(source.OwnerEmployeeId).ToArray();
            query = query.Where(e=>memberIds.Contains(e.EmployeeID));
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            var value = search.Trim();
            query = query.Where(x => x.EmployeeCode.Contains(value) || (x.LastName + " " + x.FirstName).Contains(value) ||
                x.Branch != null && x.Branch.BranchName.Contains(value) || x.Department != null && x.Department.DepartmentName.Contains(value) ||
                x.Position != null && x.Position.PositionName.Contains(value));
        }
        return await query.OrderBy(x => x.LastName).ThenBy(x => x.FirstName).Take(30)
            .Select(x => new WorkEmployeeLookup(x.EmployeeID, x.EmployeeCode, x.LastName + " " + x.FirstName,
                x.Branch == null ? null : x.Branch.BranchName, x.Department == null ? null : x.Department.DepartmentName)).ToListAsync(ct);
    }
}
