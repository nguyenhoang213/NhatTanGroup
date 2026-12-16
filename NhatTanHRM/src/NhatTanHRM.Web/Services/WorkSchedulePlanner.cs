using System.Security.Cryptography;
using System.Linq.Expressions;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;

namespace NhatTanHRM.Services;

public sealed class WorkSchedulePlanner(ApplicationDbContext db, IReadOnlyList<ScheduleReviewItem>? drafts = null)
{
    public sealed record Change(WorkSchedule? Before, WorkSchedule? After);
    public sealed record Plan(List<Change> Changes, List<string> Warnings)
    {
        public string Confirmation => Convert.ToHexString(SHA256.HashData(
            JsonSerializer.SerializeToUtf8Bytes(new { Changes, Warnings }, ShiftRules.Json)));
    }

    public static string Version(WorkSchedule schedule) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(Clone(schedule), ShiftRules.Json)));

    public async Task<Plan> BuildBatchAsync(ScheduleBatchEdit[] edits, CancellationToken cancellationToken)
    {
        if (edits.Length is 0 or > 10000 || edits.Any(edit => edit is null || edit.EmployeeId <= 0 || edit.BranchId <= 0 ||
            edit.Date < new DateOnly(1900, 1, 8) || edit.Date > new DateOnly(9998, 12, 24) ||
            (edit.DayOff && edit.ShiftId.HasValue) || (!edit.ScheduleId.HasValue && !edit.DayOff && !edit.ShiftId.HasValue)))
            throw new ArgumentException("Thông tin thay đổi lịch không hợp lệ. Chọn tối đa 10.000 thay đổi.");

        if (edits.Where(e => e.ScheduleId.HasValue).GroupBy(e => e.ScheduleId).Any(g => g.Count() > 1) ||
            edits.Where(e => !e.ScheduleId.HasValue).GroupBy(e => new ScheduleCell(e.EmployeeId, e.Date)).Any(g => g.Count() > 1))
            throw new ArgumentException("Có mục lịch xuất hiện nhiều lần trong danh sách thay đổi.");

        var employeeIds = edits.Select(e => e.EmployeeId).Distinct().ToArray();
        var employees = await db.Employees.AsNoTracking().Where(e => e.isActive && EF.Parameter(employeeIds).Contains(e.EmployeeID))
            .Select(e => new { e.EmployeeID, e.BranchID })
            .ToDictionaryAsync(e => e.EmployeeID, e => e.BranchID, cancellationToken);
        if (edits.Any(e => !employees.TryGetValue(e.EmployeeId, out var branch) || branch != e.BranchId))
            throw new ArgumentException("Có nhân viên không còn hoạt động tại chi nhánh đã chọn.");

        var editDates = edits.Select(edit => edit.Date).Distinct().ToArray();
        var dates = editDates.SelectMany(date => Enumerable.Range(-6, 13).Select(date.AddDays)).Distinct().ToArray();
        var last = editDates.Max();
        var existing = await ReadAsync(s => employeeIds.Contains(s.EmployeeId) &&
                (dates.Contains(s.WorkDate) ||
                    s.WorkDate <= last && !s.IsDayOff && s.Configuration != null && s.Configuration.Contains(WorkScheduleRules.DispatchJson)), cancellationToken);
        var existingById = existing.ToDictionary(s => s.Id);
        var editedIds = edits.Select(e => e.ScheduleId).OfType<long>().ToHashSet();
        var byEmployee = existing.Where(s => !editedIds.Contains(s.Id))
            .GroupBy(s => s.EmployeeId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var shiftIds = edits.Select(e => e.ShiftId).OfType<int>().Distinct().ToArray();
        var shifts = await db.WorkShifts.AsNoTracking().Where(s => s.IsActive && EF.Parameter(shiftIds).Contains(s.Id))
            .Include(s => s.Branches).ToDictionaryAsync(s => s.Id, cancellationToken);
        var templates = new Dictionary<int, WorkSchedule>();
        var plan = new Plan([], []);
        foreach (var edit in edits)
        {
            WorkSchedule? before = null;
            if (edit.ScheduleId is long id && (!existingById.TryGetValue(id, out before) ||
                before.EmployeeId != edit.EmployeeId || before.BranchId != edit.BranchId || before.WorkDate != edit.Date ||
                before.Status == WorkScheduleStatus.Locked || Version(before) != edit.Version))
                throw new ArgumentException($"Lịch ngày {edit.Date:dd/MM/yyyy} của nhân viên #{edit.EmployeeId} đã thay đổi hoặc bị khóa.");

            if (!edit.DayOff && edit.ShiftId is null)
            {
                plan.Changes.Add(new(before, null));
                continue;
            }

            WorkSchedule draft;
            if (edit.ShiftId is int shiftId)
            {
                if (!shifts.TryGetValue(shiftId, out var shift) ||
                    (shift.Branches.Count > 0 && shift.Branches.All(b => b.BranchId != edit.BranchId)))
                    throw new ArgumentException("Ca đã ngừng sử dụng hoặc không áp dụng cho chi nhánh này.");
                if (shift.UpdatedAtUtc != edit.ShiftUpdatedAtUtc)
                    throw new ArgumentException("Ca mẫu vừa thay đổi. Hãy tải lại và chọn ca mới trước khi lưu.");
                if (!templates.TryGetValue(shiftId, out draft!))
                    templates[shiftId] = draft = Create(shiftId, null, false, shifts);
            }
            else
            {
                draft = Create(null, null, true, shifts);
            }

            var after = before is null ? new WorkSchedule { Status = WorkScheduleStatus.Published } : Clone(before);
            after.EmployeeId = edit.EmployeeId;
            after.BranchId = edit.BranchId;
            after.WorkDate = edit.Date;
            after.WorkShiftId = draft.WorkShiftId;
            after.IsDayOff = draft.IsDayOff;
            after.IsCustomized = draft.IsCustomized;
            after.Configuration = draft.Configuration;
            after.WorkMinutes = draft.WorkMinutes;
            if (!byEmployee.TryGetValue(edit.EmployeeId, out var rows))
                byEmployee[edit.EmployeeId] = rows = [];
            if (rows.Any(row => WorkScheduleRules.ConflictDates(row, after) && WorkScheduleRules.Conflicts(row, after)))
                throw new ArgumentException($"Trùng giờ hoặc ngày nghỉ vào {edit.Date:dd/MM/yyyy} của nhân viên #{edit.EmployeeId}.");
            rows.Add(after);
            if (before is null || Version(before) != Version(after))
                plan.Changes.Add(new(before, after));
        }
        return plan;
    }

    public async Task<Plan> BuildAsync(ScheduleCommand command, CancellationToken cancellationToken)
    {
        if (command.Note?.Length > 500 || command.Policy is not ("skip" or "replace" or "append") ||
            command.Cells is null || command.Cells.Any(cell => cell is null) || command.EmployeeIds is null)
            throw new ArgumentException("Thông tin thao tác không hợp lệ.");

        var workBranchId = command.BranchId;
        if (command.SupportBranchId is int supportBranchId)
        {
            if (command.Operation != "assign" || command.ScheduleId.HasValue || command.Policy != "append" ||
                command.ShiftId.HasValue || command.Configuration is null || supportBranchId == command.BranchId ||
                !await db.Branches.AsNoTracking().AnyAsync(b => b.BranchId == supportBranchId && b.isActive, cancellationToken))
                throw new ArgumentException("Chọn cơ sở hỗ trợ đang hoạt động, khác cơ sở của nhân viên.");
            workBranchId = supportBranchId;
        }

        if (command.Operation == "copy" && command.CopyTarget is not null && command.ScheduleId is null)
            return await BuildScopedCopyAsync(command, cancellationToken);

        var plan = new Plan([], []);
        if (command.ScheduleId is long id)
        {
            var selected = (await ReadAsync(s => s.Id == id && s.BranchId == command.BranchId, cancellationToken)).SingleOrDefault()
                ?? throw new ArgumentException("Ca đã thay đổi hoặc không còn tồn tại.");
            return await EditAsync(command, selected, plan, cancellationToken);
        }

        var dates = command.Cells.Length > 0 ? [] : WorkScheduleRules.Dates(command);
        var selectedEmployees = command.EmployeeIds.Distinct().ToArray();
        if (command.Cells.Length > 10000 || (long)dates.Length * selectedEmployees.Length > 10000)
            throw new ArgumentException("Chọn tối đa 10.000 ô lịch mỗi lần.");

        var cells = (command.Cells.Length > 0 ? command.Cells :
            selectedEmployees.SelectMany(employee => dates.Select(date => new ScheduleCell(employee, date)))).Distinct()
            .OrderBy(cell => cell.Date).ThenBy(cell => cell.EmployeeId).ToArray();
        if (cells.Length is 0 or > 10000 || cells.Any(cell => cell.Date < new DateOnly(1900, 1, 8) ||
                cell.Date > new DateOnly(9998, 12, 24)))
            throw new ArgumentException("Chọn từ 1 đến 10.000 ô lịch và ngày hợp lệ.");

        var employeeIds = cells.Select(cell => cell.EmployeeId).Distinct().ToArray();
        var validEmployees = await db.Employees.CountAsync(e => e.isActive && e.BranchID == command.BranchId &&
            employeeIds.Contains(e.EmployeeID), cancellationToken);
        if (validEmployees != employeeIds.Length)
            throw new ArgumentException("Có nhân viên không còn làm việc tại chi nhánh đã chọn.");

        var first = cells[0].Date;
        var last = cells[^1].Date;
        if (last.DayNumber - first.DayNumber > 365)
            throw new ArgumentException("Chọn phạm vi tối đa 366 ngày mỗi lần.");

        var sourceStart = command.SourceStart ?? first;
        var sourceEnd = command.SourceEnd ?? sourceStart;
        List<WorkSchedule> copies = [];
        if (command.Operation == "copy")
        {
            if (command.SourceStart is null)
                throw new ArgumentException("Chọn ngày bắt đầu nguồn.");
            if (sourceStart < new DateOnly(1900, 1, 1) || sourceEnd < sourceStart || sourceEnd.DayNumber - sourceStart.DayNumber > 365)
                throw new ArgumentException("Khoảng ngày nguồn không hợp lệ.");
            copies = await ReadAsync(s => s.BranchId == command.BranchId && employeeIds.Contains(s.EmployeeId) &&
                s.WorkDate >= sourceStart && s.WorkDate <= sourceEnd, cancellationToken);
        }
        var endOffset = command.SupportBranchId.HasValue ? LastOffset(command.Configuration) : LastOffset(copies);
        var existing = await LoadNearbyAsync(employeeIds, first, last, cancellationToken, endOffset);
        var byCell = existing.Where(s => s.BranchId == workBranchId).ToLookup(s => new ScheduleCell(s.EmployeeId, s.WorkDate));
        if (command.Operation is "delete" or "publish" or "lock")
        {
            foreach (var cell in cells)
            foreach (var row in byCell[cell])
            {
                if (row.Status == WorkScheduleStatus.Locked)
                    plan.Warnings.Add($"Lịch #{row.Id} đã khóa.");
                else if (command.Operation == "delete")
                    plan.Changes.Add(new(row, null));
                else if ((command.Operation == "publish" && row.Status == WorkScheduleStatus.Draft) ||
                    (command.Operation == "lock" && row.Status == WorkScheduleStatus.Published))
                {
                    var updated = Clone(row);
                    updated.Status = command.Operation == "publish" ? WorkScheduleStatus.Published : WorkScheduleStatus.Locked;
                    plan.Changes.Add(new(row, updated));
                }
            }
            return plan;
        }

        var series = Guid.Empty;
        var shiftSources = await LoadShiftsAsync(workBranchId, cancellationToken);
        var pattern = command.Operation == "pattern"
            ? await db.WorkSchedulePatterns.AsNoTracking().SingleOrDefaultAsync(p => p.Id == command.PatternId, cancellationToken)
                ?? throw new ArgumentException("Mẫu lịch không còn tồn tại.")
            : null;
        var patternItems = pattern is null ? null :
            JsonSerializer.Deserialize<SchedulePatternItem[]>(pattern.Configuration, ShiftRules.Json)!;
        if (pattern is not null && (command.PatternOffset < 0 || command.PatternOffset >= pattern.CycleDays))
            throw new ArgumentException("Vị trí bắt đầu phải nằm trong chu kỳ.");

        var copyLookup = copies.ToLookup(s => new ScheduleCell(s.EmployeeId, s.WorkDate));
        var draft = command.Operation switch
        {
            "assign" => Create(command.ShiftId, command.Configuration is { } configuration
                ? configuration with { IsDispatch = command.SupportBranchId.HasValue } : null, false, shiftSources),
            "off" => Create(null, null, true, shiftSources),
            "pattern" or "copy" => null,
            _ => throw new ArgumentException("Thao tác xếp lịch không hợp lệ.")
        };

        var activeRows = existing.GroupBy(s => s.EmployeeId).ToDictionary(g => g.Key, g => g.ToList());
        foreach (var cell in cells)
        {
            var proposals = draft is not null ? new[] { Clone(draft) } :
                pattern is not null ? patternItems!.Where(item => item.Day ==
                    WorkScheduleRules.CycleDay(cell.Date, first, pattern.CycleDays, command.PatternOffset))
                    .Select(item => Create(item.ShiftId, item.Configuration, item.DayOff, shiftSources)).ToArray() :
                copyLookup[new ScheduleCell(cell.EmployeeId, sourceStart.AddDays(
                    (cell.Date.DayNumber - first.DayNumber) % (sourceEnd.DayNumber - sourceStart.DayNumber + 1)))]
                    .Select(Clone).ToArray();

            if (proposals.Length == 0)
                continue;

            if (!activeRows.TryGetValue(cell.EmployeeId, out var employeeRows))
                activeRows[cell.EmployeeId] = employeeRows = [];

            var current = byCell[cell].ToArray();

            for (var index = 0; index < proposals.Length; index++)
            {
                var row = proposals[index];
                row.Id = 0;
                row.EmployeeId = cell.EmployeeId;
                row.BranchId = workBranchId;
                row.WorkDate = cell.Date;
                row.Status = WorkScheduleStatus.Published;
                row.SeriesId = command.Operation is "assign" or "off" &&
                    (cells.Length > 1 || command.Repeat is "daily" or "weekly" or "days") ? series : null;
                row.Note = command.Note ?? (command.Operation == "copy" ? row.Note : null);
            }

            PlanCell(plan, cell, command.Policy, current, employeeRows, proposals);
        }

        return plan;
    }

    private async Task<Plan> BuildScopedCopyAsync(ScheduleCommand command, CancellationToken cancellationToken)
    {
        var earliest = new DateOnly(1900, 1, 8);
        var latest = new DateOnly(9998, 12, 24);
        if (command.SourceStart is not DateOnly sourceStart || command.SourceEnd is not DateOnly sourceEnd ||
            command.End is not DateOnly end || sourceStart < earliest || sourceEnd > latest ||
            sourceEnd < sourceStart || sourceEnd.DayNumber - sourceStart.DayNumber > 365 ||
            command.Start < earliest || end > latest || end < command.Start || end.DayNumber - command.Start.DayNumber > 365)
            throw new ArgumentException("Chọn khoảng ngày nguồn và ngày đích hợp lệ, tối đa 366 ngày mỗi khoảng.");

        var employees = db.Employees.AsNoTracking().Where(e => e.isActive && e.BranchID != null);
        var targets = command.CopyTarget switch
        {
            "all" => employees,
            "branch" when command.BranchId > 0 => employees.Where(e => e.BranchID == command.BranchId),
            "person" when command.TargetEmployeeId is > 0 => employees.Where(e => e.EmployeeID == command.TargetEmployeeId),
            _ => throw new ArgumentException("Chọn phạm vi nhận lịch hợp lệ.")
        };
        if (command.SourceEmployeeId is int sourceId &&
            !await employees.AnyAsync(e => e.EmployeeID == sourceId, cancellationToken))
            throw new ArgumentException("Nhân viên nguồn không còn hoạt động tại cơ sở.");

        var days = end.DayNumber - command.Start.DayNumber + 1;
        var recipients = await targets.OrderBy(e => e.EmployeeID)
            .Select(e => new { e.EmployeeID, BranchId = e.BranchID!.Value })
            .Take(10000 / days + 1).ToListAsync(cancellationToken);
        if (recipients.Count == 0 || recipients.Count * days > 10000)
            throw new ArgumentException("Phạm vi nhận lịch phải có từ 1 đến 10.000 ô lịch.");

        var recipientIds = recipients.Select(e => e.EmployeeID).ToArray();
        var sourceIds = command.SourceEmployeeId is int employeeId ? new[] { employeeId } : recipientIds;
        var homeBranches = await employees.Where(e => sourceIds.Contains(e.EmployeeID)).ToDictionaryAsync(e => e.EmployeeID, e => e.BranchID, cancellationToken);
        var sourceRows = (await ReadAsync(s => sourceIds.Contains(s.EmployeeId) && s.WorkDate >= sourceStart && s.WorkDate <= sourceEnd, cancellationToken))
            .Where(s => homeBranches.GetValueOrDefault(s.EmployeeId) == s.BranchId).ToList();
        var sourceByCell = sourceRows.ToLookup(s => new ScheduleCell(s.EmployeeId, s.WorkDate));
        var shiftIds = sourceRows.Select(s => s.WorkShiftId).OfType<int>().Distinct().ToArray();
        var shiftBranches = await db.WorkShifts.AsNoTracking().Where(s => EF.Parameter(shiftIds).Contains(s.Id))
            .Select(s => new { s.Id, Branches = s.Branches.Select(b => b.BranchId).ToArray() })
            .ToDictionaryAsync(s => s.Id, s => s.Branches, cancellationToken);

        var existing = await LoadNearbyAsync(recipientIds, command.Start, end, cancellationToken, LastOffset(sourceRows));
        var byCell = existing.ToLookup(row => new ScheduleCell(row.EmployeeId, row.WorkDate));
        var byEmployee = existing.ToLookup(row => row.EmployeeId);
        var plan = new Plan([], []);
        var sourceLength = sourceEnd.DayNumber - sourceStart.DayNumber + 1;
        foreach (var recipient in recipients)
        {
            var employeeRows = byEmployee[recipient.EmployeeID].ToList();
            var sourceEmployeeId = command.SourceEmployeeId ?? recipient.EmployeeID;
            for (var offset = 0; offset < days; offset++)
            {
                var date = command.Start.AddDays(offset);
                var sourceDate = sourceStart.AddDays(offset % sourceLength);
                if (sourceEmployeeId == recipient.EmployeeID && sourceDate == date)
                    continue;

                var cell = new ScheduleCell(recipient.EmployeeID, date);
                var current = byCell[cell].Where(row => row.BranchId == recipient.BranchId).ToArray();
                var proposals = sourceByCell[new ScheduleCell(sourceEmployeeId, sourceDate)].Select(Clone).ToArray();
                if (proposals.Length == 0)
                    continue;

                foreach (var row in proposals)
                {
                    row.Id = 0;
                    row.EmployeeId = recipient.EmployeeID;
                    row.BranchId = recipient.BranchId;
                    row.WorkDate = date;
                    row.SeriesId = null;
                    row.Status = WorkScheduleStatus.Published;
                    row.Note = command.Note ?? row.Note;
                    if (row.WorkShiftId is int shiftId && shiftBranches.TryGetValue(shiftId, out var branches) &&
                        branches.Length > 0 && !branches.Contains(recipient.BranchId))
                    {
                        row.WorkShiftId = null;
                        row.IsCustomized = true;
                    }
                }
                PlanCell(plan, cell, command.Policy, current, employeeRows, proposals);
            }
        }
        return plan;
    }

    public static void PlanCell(Plan plan, ScheduleCell cell, string policy, WorkSchedule[] current,
        List<WorkSchedule> employeeRows, WorkSchedule[] proposals)
    {
        foreach (var proposal in proposals)
            WorkScheduleRules.ValidateEndDate(proposal);

        if (current.Length > 0)
            plan.Warnings.Add($"Nhân viên #{cell.EmployeeId}, {cell.Date:dd/MM/yyyy} đã có {current.Length} mục lịch.");
        if (policy == "skip" && current.Length > 0)
            return;

        var removed = policy == "replace" ? current : [];
        if (removed.Any(s => s.Status == WorkScheduleStatus.Locked))
        {
            plan.Warnings.Add($"Bỏ qua {cell.Date:dd/MM/yyyy} của nhân viên #{cell.EmployeeId} vì lịch đã khóa.");
            return;
        }

        var conflict = proposals.Any(row => employeeRows.Any(previous =>
            WorkScheduleRules.ConflictDates(row, previous) &&
            !removed.Contains(previous) && WorkScheduleRules.Conflicts(row, previous))) ||
            proposals.SelectMany((row, index) => proposals.Take(index).Select(previous => (row, previous)))
                .Any(pair => WorkScheduleRules.Conflicts(pair.row, pair.previous));
        if (conflict)
        {
            plan.Warnings.Add($"Trùng giờ hoặc ngày nghỉ của nhân viên #{cell.EmployeeId} vào {cell.Date:dd/MM/yyyy}. Đã bỏ qua.");
            return;
        }

        foreach (var row in removed)
        {
            plan.Changes.Add(new(row, null));
            employeeRows.Remove(row);
        }

        foreach (var row in proposals)
        {
            plan.Changes.Add(new(null, row));
            employeeRows.Add(row);
        }
    }

    private async Task<Plan> EditAsync(ScheduleCommand command, WorkSchedule selected, Plan plan, CancellationToken cancellationToken)
    {
        if (command.Scope is not ("one" or "future" or "series") || command.Operation is not ("edit" or "delete"))
            throw new ArgumentException("Phạm vi chỉnh sửa không hợp lệ.");

        var rows = selected.SeriesId.HasValue && command.Scope != "one"
            ? (await ReadAsync(s => s.SeriesId == selected.SeriesId && s.BranchId == selected.BranchId &&
                (command.Scope == "series" || s.WorkDate >= selected.WorkDate), cancellationToken)).OrderBy(s => s.WorkDate).ThenBy(s => s.Id).ToList()
            : [selected];

        if (rows.Any(s => s.Status == WorkScheduleStatus.Locked))
            throw new ArgumentException("Phạm vi đã chọn chứa lịch đã khóa. Hãy chọn phạm vi khác.");

        if (command.Operation == "delete")
        {
            plan.Changes.AddRange(rows.Select(row => new Change(row, null)));
            return plan;
        }

        var shifts = await LoadShiftsAsync(command.BranchId, cancellationToken);
        var isDispatch = !selected.IsDayOff && ShiftRules.Read(selected.Configuration!).IsDispatch;
        if (command.Configuration is { } configuration)
            command.Configuration = configuration with { IsDispatch = isDispatch };
        var draft = !selected.IsDayOff && command.ShiftId.HasValue && command.ShiftId == selected.WorkShiftId &&
                    !shifts.ContainsKey(command.ShiftId.Value)
            ? Create(null, command.Configuration, false, shifts)
            : Create(command.ShiftId, command.Configuration, selected.IsDayOff, shifts);
        if (draft.WorkShiftId is null && command.ShiftId == selected.WorkShiftId)
        {
            draft.WorkShiftId = selected.WorkShiftId;
            draft.IsCustomized = draft.Configuration != selected.Configuration || selected.IsCustomized;
        }

        var nearby = await LoadNearbyAsync(rows.Select(s => s.EmployeeId).Distinct().ToArray(),
            rows[0].WorkDate, rows[^1].WorkDate, cancellationToken, isDispatch ? LastOffset(command.Configuration) : 6);
        var editedIds = rows.Select(s => s.Id).ToHashSet();
        nearby.RemoveAll(s => editedIds.Contains(s.Id));
        var employeeRows = nearby.ToLookup(s => s.EmployeeId);
        var proposed = new Dictionary<int, List<WorkSchedule>>();
        foreach (var row in rows)
        {
            var updated = Clone(row);
            updated.WorkShiftId = draft.WorkShiftId;
            updated.IsCustomized = draft.IsCustomized;
            updated.Configuration = draft.Configuration;
            updated.WorkMinutes = draft.WorkMinutes;
            updated.Note = command.Note;
            WorkScheduleRules.ValidateEndDate(updated);
            if (!proposed.TryGetValue(row.EmployeeId, out var previous))
                proposed[row.EmployeeId] = previous = [];
            if (employeeRows[row.EmployeeId].Concat(previous).Any(s =>
                WorkScheduleRules.ConflictDates(s, updated) && WorkScheduleRules.Conflicts(s, updated)))
                throw new ArgumentException($"Ca bị trùng giờ hoặc ngày nghỉ vào {row.WorkDate:dd/MM/yyyy} của nhân viên #{row.EmployeeId}.");
            previous.Add(updated);
            if (row.WorkShiftId != updated.WorkShiftId || row.IsCustomized != updated.IsCustomized ||
                row.Configuration != updated.Configuration || row.WorkMinutes != updated.WorkMinutes ||
                row.Note != updated.Note)
                plan.Changes.Add(new(row, updated));
        }
        return plan;
    }

    private async Task<List<WorkSchedule>> LoadNearbyAsync(int[] employees, DateOnly first, DateOnly last,
        CancellationToken cancellationToken, int endOffset = 6)
    {
        var low = first.AddDays(-6);
        var high = last.AddDays(Math.Clamp(endOffset, 0, DateOnly.MaxValue.DayNumber - last.DayNumber));
        var rows = await ReadAsync(s => employees.Contains(s.EmployeeId) && s.WorkDate <= high &&
                (s.WorkDate >= low || !s.IsDayOff && s.Configuration != null && s.Configuration.Contains(WorkScheduleRules.DispatchJson)), cancellationToken);
        rows.RemoveAll(s => s.WorkDate < low && !WorkScheduleRules.Intersects(s, first, high));
        return rows;
    }

    private static int LastOffset(ShiftConfiguration? configuration) =>
        Math.Max(6, configuration?.Periods?.Select(period => period?.EndDay ?? 0).DefaultIfEmpty().Max() ?? 0);

    private static int LastOffset(IEnumerable<WorkSchedule> rows) =>
        rows.Where(row => !row.IsDayOff && row.Configuration!.Contains(WorkScheduleRules.DispatchJson, StringComparison.Ordinal))
            .Select(row => LastOffset(ShiftRules.Read(row.Configuration!))).DefaultIfEmpty(6).Max();

    private Task<Dictionary<int, WorkShift>> LoadShiftsAsync(int branchId, CancellationToken cancellationToken) =>
        db.WorkShifts.AsNoTracking().Where(s => s.IsActive &&
            (!s.Branches.Any() || s.Branches.Any(b => b.BranchId == branchId))).ToDictionaryAsync(s => s.Id, cancellationToken);

    private static WorkSchedule Create(int? shiftId, ShiftConfiguration? configuration, bool dayOff, Dictionary<int, WorkShift> shifts)
    {
        if (dayOff)
            return new WorkSchedule { IsDayOff = true };

        WorkShift? shift = null;
        if (shiftId.HasValue && !shifts.TryGetValue(shiftId.Value, out shift))
            throw new ArgumentException("Ca mẫu đã ngừng sử dụng hoặc không áp dụng cho chi nhánh này.");

        configuration ??= shift is null ? null : ShiftRules.Read(shift.Configuration);
        var minutes = ShiftRules.Validate(configuration, allowLongDispatch: !shiftId.HasValue);
        var snapshot = JsonSerializer.Serialize(configuration, ShiftRules.Json);
        return new WorkSchedule
        {
            WorkShiftId = shiftId, Configuration = snapshot, WorkMinutes = minutes,
            IsCustomized = shift is null || shift.Configuration != snapshot
        };
    }

    private async Task<List<WorkSchedule>> ReadAsync(Expression<Func<WorkSchedule, bool>> predicate, CancellationToken ct)
    {
        var rows = await db.WorkSchedules.AsNoTracking().Where(predicate).ToListAsync(ct);
        return Overlay(rows, drafts ?? []).Where(predicate.Compile()).OrderBy(s => s.Id).ToList();
    }

    public static List<WorkSchedule> Overlay(IEnumerable<WorkSchedule> rows, IReadOnlyList<ScheduleReviewItem> drafts)
    {
        var replaced = drafts.Select(d => d.OriginalScheduleId).OfType<long>().ToHashSet();
        var result = rows.Where(r => !replaced.Contains(r.Id)).Select(Clone).ToList();
        foreach (var item in drafts.Where(d => d.AfterJson != null))
        {
            var row = JsonSerializer.Deserialize<WorkSchedule>(item.AfterJson!, ShiftRules.Json)!;
            row.Id = item.OriginalScheduleId ?? -item.Id;
            result.Add(row);
        }
        return result;
    }

    public static WorkSchedule Clone(WorkSchedule row) => new()
    {
        Id = row.Id, EmployeeId = row.EmployeeId, BranchId = row.BranchId, WorkDate = row.WorkDate,
        WorkShiftId = row.WorkShiftId, SeriesId = row.SeriesId, Status = row.Status,
        IsDayOff = row.IsDayOff, IsCustomized = row.IsCustomized, Configuration = row.Configuration,
        WorkMinutes = row.WorkMinutes, Note = row.Note
    };
}
