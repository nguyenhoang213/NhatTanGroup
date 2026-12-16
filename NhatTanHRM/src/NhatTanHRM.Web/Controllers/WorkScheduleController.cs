using System.Data;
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
[AutoValidateAntiforgeryToken]

public sealed partial class WorkScheduleController(
    ApplicationDbContext db, ILogger<WorkScheduleController> logger,
    PermissionService permissions, ApprovalWorkflowService workflows) : Controller
{
    public async Task<IActionResult> Index(int? branchId, CancellationToken cancellationToken)
    {
        var branches = await db.Branches.AsNoTracking().InDisplayOrder().ToListAsync(cancellationToken);
        ViewBag.Branches = branches;
        ViewBag.BranchId = branchId;
        return View();
    }

    [HttpGet]
    public async Task<IActionResult> Grid(int? branchId, DateOnly start, DateOnly end,
        string? keyword, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid || start < new DateOnly(1900, 1, 8) ||
            end > new DateOnly(9998, 12, 24) || end < start ||
            end.DayNumber - start.DayNumber > 365)
            return BadRequest(new { message = "Khoảng ngày xem không hợp lệ." });

        var employees = db.Employees.AsNoTracking().Where(e => e.isActive &&
            (branchId == null || e.BranchID == branchId));
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var name = keyword.Trim();
            employees = employees.Where(e => e.EmployeeCode.Contains(name) || (e.LastName + " " + e.FirstName).Contains(name));
        }

        var people = await employees.OrderBy(e => e.BranchID == null).ThenBy(e => e.Branch!.SortOrder <= 0 ? int.MaxValue : e.Branch.SortOrder).ThenBy(e => e.BranchID)
            .ThenBy(e => e.EmployeeCode).Select(e => new ScheduleEmployee(e.EmployeeID,
            e.EmployeeCode, e.LastName + " " + e.FirstName, e.BranchID,
            e.Branch == null ? "Chưa phân chi nhánh" : e.Branch.BranchName,
            e.Profile == null ? null : e.Profile.AvatarPath) { IsProbation = e.EmploymentStage == EmploymentStage.Probation,
                ProbationStart = e.ProbationStartDate, ProbationEnd = e.ProbationEndDate }).ToListAsync(cancellationToken);
        var schedules = await WorkScheduleRangeQuery.InRange(db, db.WorkSchedules.AsNoTracking(), start, end)
            .Where(s => employees.Any(e => e.EmployeeID == s.EmployeeId) &&
                (s.BranchId == s.Employee.BranchID || !s.IsDayOff && s.Configuration != null && s.Configuration.Contains(WorkScheduleRules.DispatchJson)))
            .OrderBy(s => s.Id).Select(s => new { Row = s, BranchName = s.Branch.BranchName }).ToListAsync(cancellationToken);
        var shifts = await db.WorkShifts.AsNoTracking().Where(s => s.IsActive &&
            (branchId == null || !s.Branches.Any() || s.Branches.Any(b => b.BranchId == branchId)))
            .OrderBy(s => s.Code).Select(s => new { s.Id, s.Code, s.Configuration, s.UpdatedAtUtc,
                BranchIds = s.Branches.Select(b => b.BranchId).ToArray() }).ToListAsync(cancellationToken);
        var leaves = await WorkRequestRules.ApprovedLeaveInRange(db, start.ToDateTime(TimeOnly.MinValue),
                end.AddDays(1).ToDateTime(TimeOnly.MinValue))
            .Where(row => employees.Any(employee => employee.EmployeeID == row.EmployeeId))
            .OrderBy(row => row.StartsAt).ThenBy(row => row.Id)
            .Select(row => new LeaveScheduleCalendar.Entry(row.Id, row.EmployeeId, row.StartsAt, row.EndsAt, row.LeaveTypeName))
            .ToListAsync(cancellationToken);
        var overtime = await OvertimeScheduleCalendar.Approved(db.WorkRequests.AsNoTracking()
            .Where(row => employees.Any(employee => employee.EmployeeID == row.EmployeeId)), start, end)
            .ToListAsync(cancellationToken);
        var draftItems = await DraftItemsAsync(cancellationToken);
        var ids = people.Select(p => p.Id).ToHashSet();
        var branchNames = await db.Branches.AsNoTracking().ToDictionaryAsync(b => b.BranchId, b => b.BranchName, cancellationToken);
        var draftIds = draftItems.Select(d => d.OriginalScheduleId ?? -d.Id).ToHashSet();
        var visible = WorkSchedulePlanner.Overlay(schedules.Select(s => s.Row), draftItems)
            .Where(s => ids.Contains(s.EmployeeId) && WorkScheduleRules.Intersects(s, start, end)).ToList();
        var planBranchIds=new List<int>();var pastEditBranchIds=new List<int>();
        foreach(var branch in people.Select(p=>p.BranchId).OfType<int>().Distinct()){
            if(await permissions.AllowsAsync(Actor,"Schedules.Plan",new(BranchId:branch),cancellationToken) &&
                await permissions.AllowsAsync(Actor,"Schedules.Save",new(BranchId:branch),cancellationToken))planBranchIds.Add(branch);
            else if(await permissions.AllowsAsync(Actor,"Schedules.Approve",new(BranchId:branch),cancellationToken) &&
                await SchedulePastEditAccess.IsConfiguredLevel2(db,Actor,branch,cancellationToken))pastEditBranchIds.Add(branch);
        }
        return Json(new
        {
            editPermissions=new{planBranchIds,pastEditBranchIds,today=SchedulePastEditAccess.Today.ToString("yyyy-MM-dd")},
            people, shifts,
            leaves = leaves.SelectMany(entry => LeaveScheduleCalendar.Days(entry, start, end))
                .Select(entry => new { entry.EmployeeId, entry.Day, entry.StartMinute, entry.EndMinute, entry.Name }),
            overtime = overtime.SelectMany(entry => OvertimeScheduleCalendar.Days(entry, start, end))
                .Select(entry => new { entry.EmployeeId, entry.Day, entry.StartMinute, entry.EndMinute }),
            schedules = visible.Select(item =>
            {
                var row = item;
                return new
                {
                    row.Id, row.EmployeeId, row.BranchId, BranchName = branchNames.GetValueOrDefault(row.BranchId, ""), IsDraft = draftIds.Contains(row.Id), row.WorkDate, row.WorkShiftId, row.SeriesId, row.Status,
                    row.IsDayOff, row.IsCustomized, row.Configuration, row.WorkMinutes, row.Note,
                    Version = WorkSchedulePlanner.Version(row)
                };
            })
        });
    }

    [HttpGet]
    public async Task<IActionResult> CopyPeople(CancellationToken cancellationToken)
    {
        var people = await db.Employees.AsNoTracking().Where(e => e.isActive && e.BranchID != null)
            .OrderBy(e => e.Branch!.SortOrder <= 0 ? int.MaxValue : e.Branch.SortOrder).ThenBy(e => e.BranchID).ThenBy(e => e.EmployeeCode)
            .Select(e => new { Id = e.EmployeeID, Code = e.EmployeeCode,
                Name = e.LastName + " " + e.FirstName, Branch = e.Branch!.BranchName })
            .ToListAsync(cancellationToken);
        return Json(people);
    }

    [HttpPost]
    public async Task<IActionResult> Plan([FromBody] ScheduleCommand command, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid || command is null)
            return BadRequest(new { message = "Dữ liệu lịch không hợp lệ." });

        if (command.Operation is "publish" or "lock")
            return BadRequest(new { message = "Dùng bước xác nhận và công khai lịch để đưa lịch vào sử dụng." });
        try
        {
            if (string.IsNullOrEmpty(command.Confirmation))
            {
                var previewPlanner = new WorkSchedulePlanner(db, await DraftItemsAsync(cancellationToken));
                var preview = await previewPlanner.BuildAsync(command, cancellationToken);
                return Json(new { preview.Changes, preview.Warnings, preview.Confirmation });
            }

            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            var planner = new WorkSchedulePlanner(db, await DraftItemsAsync(cancellationToken));
            var plan = await planner.BuildAsync(command, cancellationToken);
            if (plan.Confirmation != command.Confirmation)
                return Conflict(new { message = "Lịch vừa thay đổi. Vui lòng kiểm tra lại thông tin trước khi lưu." });

            var group = Guid.NewGuid();
            var seriesRows = plan.Changes.Where(c => c.Before is null && c.After?.SeriesId == Guid.Empty)
                .Select(c => c.After!).ToArray();
            if (seriesRows.Length > 0)
            {
                db.WorkScheduleSeries.Add(new WorkScheduleSeries
                {
                    Id = group,
                    StartDate = command.Cells.Length == 0 ? command.Start : command.Cells.Min(cell => cell.Date),
                    EndDate = command.Cells.Length == 0 ? command.End ?? command.Start : command.Cells.Max(cell => cell.Date),
                    Rule = JsonSerializer.Serialize(new
                    {
                        command.Repeat, command.Interval, command.Days,
                        Cells = command.Cells.Length == 0 ? null : command.Cells
                    }, ShiftRules.Json)
                });
            }
            await StagePlanAsync(plan, group, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return Json(new { message = $"Đã lưu nháp {plan.Changes.Count} thay đổi. Lịch chưa công khai.", count = plan.Changes.Count });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (Exception ex) when (ex is DbUpdateException or System.Data.Common.DbException)
        {
            logger.LogWarning(ex, "Không thể lưu thao tác xếp lịch tại chi nhánh {BranchId}", command.BranchId);
            return Conflict(new { message = "Không thể lưu lịch. Hãy tải lại lịch và thử lại." });
        }
    }

    [HttpPost]
    public async Task<IActionResult> SaveBatch([FromBody] ScheduleBatchEdit[] edits, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid || edits is null)
            return BadRequest(new { message = "Dữ liệu lịch không hợp lệ." });

        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            var plan = await new WorkSchedulePlanner(db, await DraftItemsAsync(cancellationToken)).BuildBatchAsync(edits, cancellationToken);
            await StagePlanAsync(plan, Guid.NewGuid(), cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return Json(new { message = $"Đã lưu nháp {plan.Changes.Count} thay đổi. Lịch chưa công khai.", count = plan.Changes.Count });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (Exception ex) when (ex is DbUpdateException or System.Data.Common.DbException)
        {
            logger.LogWarning(ex, "Không thể lưu các thay đổi trên bảng lịch.");
            return Conflict(new { message = "Không thể lưu lịch. Hãy tải lại lịch và thử lại." });
        }
    }

    private async Task PersistPlanAsync(WorkSchedulePlanner.Plan plan, Guid group, string? operation, string? note,
        CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;

        var audits = new List<(WorkSchedule Row, AuditLog Audit)>();
        foreach (var change in plan.Changes)
        {
            var row = change.After ?? change.Before!;
            if (change.After is null)
                db.WorkSchedules.Remove(row);
            else if (change.Before is null)
            {
                if (row.SeriesId == Guid.Empty)
                    row.SeriesId = group;
                db.WorkSchedules.Add(row);
            }
            else
                db.WorkSchedules.Update(row);

            audits.Add((row, new AuditLog
            {
                EntityName = nameof(WorkSchedule), EmployeeID = row.EmployeeId,
                UserID = User.FindFirstValue(ClaimTypes.NameIdentifier), UserName = User.Identity?.Name,
                CreatedAt = now, Action = operation ?? (change.After is null ? "delete" : change.Before is not null ? "edit" : row.IsDayOff ? "off" : "assign"),
                Description = note,
                OldValues = change.Before is null ? null : JsonSerializer.Serialize(WorkSchedulePlanner.Clone(change.Before), ShiftRules.Json)
            }));
        }

        var shiftIds = plan.Changes.Select(c => c.After?.WorkShiftId).OfType<int>().Distinct().ToArray();
        if (shiftIds.Length > 0)
            await db.WorkShifts.Where(s => EF.Parameter(shiftIds).Contains(s.Id) && !s.WasScheduled)
                .ExecuteUpdateAsync(update => update.SetProperty(s => s.WasScheduled, true), cancellationToken);

        await db.SaveChangesAsync(cancellationToken);
        for (var index = 0; index < audits.Count; index++)
        {
            var (row, audit) = audits[index];
            audit.EntityID = row.Id.ToString();
            audit.NewValues = plan.Changes[index].After is null ? null : JsonSerializer.Serialize(WorkSchedulePlanner.Clone(row), ShiftRules.Json);
            db.AuditLogs.Add(audit);
        }

        if (operation != "lock")
        {
            var affected = plan.Changes.Where(c => c.Before?.Status == WorkScheduleStatus.Published ||
                c.After?.Status == WorkScheduleStatus.Published).Select(c => c.After ?? c.Before!).ToLookup(s => s.EmployeeId);
            if (affected.Count > 0)
            {
                var title = operation == "publish" || plan.Changes.All(change => change.Before is null)
                    ? "Đã sắp xếp lịch làm việc" : "Lịch làm việc đã thay đổi";
                var ids = affected.Select(g => g.Key).ToArray();
                var users = await db.Users.Where(u => u.isActive && u.EmployeeID.HasValue && EF.Parameter(ids).Contains(u.EmployeeID.Value))
                    .Select(u => new { u.Id, EmployeeId = u.EmployeeID!.Value }).ToListAsync(cancellationToken);
                foreach (var user in users)
                {
                    var dates = affected[user.EmployeeId].Select(s => s.WorkDate).Distinct().Order().ToArray();
                    db.Notifications.Add(new Notification
                    {
                        UserId = user.Id, Category = NotificationCategory.Schedule, Target = NotificationTarget.PersonalSchedule,
                        ReferenceId = user.EmployeeId,
                        EventKey = $"schedule:{group:N}", SentAtUtc = now, PushEligible = true,
                        Title = title,
                        Message = $"Có thay đổi lịch trong {dates.Length} ngày từ {dates[0]:dd/MM/yyyy} đến {dates[^1]:dd/MM/yyyy}."
                    });
                }
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    [HttpGet]
    public async Task<IActionResult> History(int page = 1, CancellationToken cancellationToken = default)
    {
        page = Math.Clamp(page, 1, 10000);
        ViewBag.Page = page;
        var entries = await db.AuditLogs.AsNoTracking().Where(log => log.EntityName == nameof(WorkSchedule))
            .OrderByDescending(log => log.AuditLogID).Skip((page - 1) * 40).Take(41).ToListAsync(cancellationToken);
        ViewBag.HasNext = entries.Count > 40;
        var employeeIds = entries.Select(log => log.EmployeeID).OfType<int>().Distinct().ToArray();
        ViewBag.EmployeeNames = await db.Employees.AsNoTracking().Where(e => employeeIds.Contains(e.EmployeeID))
            .ToDictionaryAsync(e => e.EmployeeID, e => e.EmployeeCode + " - " + e.LastName + " " + e.FirstName, cancellationToken);
        return View(entries.Take(40).ToList());
    }
}
