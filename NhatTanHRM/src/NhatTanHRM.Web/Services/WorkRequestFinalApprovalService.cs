using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;

namespace NhatTanHRM.Services;

/// <summary>Applies the existing leave and overtime business rules only at final approval.</summary>
public sealed class WorkRequestFinalApprovalService(ApplicationDbContext db, IConfiguration configuration)
{
    public async Task ApproveAsync(WorkRequest item, string actor, decimal? quantity,
        DateTime? approvedStart, DateTime? approvedEnd, CancellationToken ct)
    {
        if (item.Kind == WorkRequestKind.Leave)
        {
            await EnsureNoActualOverlapAsync(item, item.StartsAt, item.EndsAt, ct);
            var schedules = await WorkRequestRules.Schedules(db, item.EmployeeId, item.StartsAt, item.EndsAt, ct);
            var impact = WorkRequestRules.LeaveImpact(schedules, item.StartsAt, item.EndsAt);
            item.ScheduledLeaveMinutes = impact.Minutes;
            item.LeaveQuantity = WorkRequestRules.LeaveQuantity(item.LeaveUnit!.Value, item.FullDay, impact, quantity,
                item.StartsAt, item.EndsAt);
            if (item.DeductAnnualLeave) await ApplyBalanceAsync(item, item.LeaveQuantity.Value, actor, ct);
            return;
        }

        if (item.Kind != WorkRequestKind.Overtime) throw new RequestRuleException("Loại đơn không hợp lệ.");
        await SetApprovedOvertimeAsync(item, approvedStart, approvedEnd, ct);
    }

    public async Task SetApprovedOvertimeAsync(WorkRequest item, DateTime? approvedStart,
        DateTime? approvedEnd, CancellationToken ct)
    {
        var start = approvedStart ?? item.StartsAt;
        var end = approvedEnd ?? item.EndsAt;
        if (start < item.StartsAt || end > item.EndsAt || end <= start)
            throw new RequestRuleException("Khoảng duyệt phải nằm trong thời gian đăng ký.");
        var pause = ClipBreak(OvertimeRules.Break(item.StartsAt, item.EndsAt,
            item.RequestedBreakStart, item.RequestedBreakMinutes), start, end);
        var analysis = await OvertimeRules.Analyze(db, item.EmployeeId, item.Id, start, end, pause, ct);
        if (analysis.OverlapsShift || analysis.MissingDay || analysis.Minutes < 1)
            throw new RequestRuleException("Kiểm tra lịch liên quan, loại ngày và thời lượng trước khi duyệt.");
        if ((int)analysis.Minutes != analysis.Minutes)
            throw new RequestRuleException("Khoảng duyệt cần tính theo phút tròn.");
        await CheckOvertimeLimitsAsync(item, start, end, (int)analysis.Minutes, ct);
        item.ApprovedStart = start;
        item.ApprovedEnd = end;
        item.ApprovedMinutes = (int)analysis.Minutes;
    }

    public async Task CheckOvertimeLimitsAsync(WorkRequest item, DateTime start, DateTime end,
        int minutes, CancellationToken ct)
    {
        var section = configuration.GetSection($"Overtime:Limits:{item.BranchId}");
        if (section.GetValue<bool>("Confirmed") != true || section.GetValue<int>("DailyMinutes") is not > 0 ||
            section.GetValue<int>("MonthlyMinutes") is not > 0 || section.GetValue<int>("AnnualMinutes") is not > 0)
            return;
        for (var day = start.Date; day <= end.AddTicks(-1).Date; day = day.AddDays(1))
        {
            var month = new DateTime(day.Year, day.Month, 1);
            var year = new DateTime(day.Year, 1, 1);
            var dailyLimit = section.GetValue<int>("DailyMinutes");
            var monthlyLimit = section.GetValue<int>("MonthlyMinutes");
            var annualLimit = section.GetValue<int>("AnnualMinutes");
            if (await Usage(day, day.AddDays(1)) + minutes > dailyLimit ||
                await Usage(month, month.AddMonths(1)) + minutes > monthlyLimit ||
                await Usage(year, year.AddYears(1)) + minutes > annualLimit)
                throw new RequestRuleException("Thời gian đề xuất vượt giới hạn cấu hình. Kiểm tra dữ liệu và quy định áp dụng.");
        }
        Task<long> Usage(DateTime from, DateTime to) => db.WorkRequests.Where(row => row.EmployeeId == item.EmployeeId &&
            row.Id != item.Id && row.Status == WorkRequestStatus.Approved && row.ApprovedMinutes != null &&
            ((row.StartsAt < to && row.EndsAt > from) || (row.ActualStart < to && row.ActualEnd > from)))
            .SumAsync(row => (long)(row.ApprovedMinutes ?? 0), ct);
    }

    public async Task EnsureNoActualOverlapAsync(WorkRequest item, DateTime start, DateTime end, CancellationToken ct)
    {
        if (await WorkRequestRules.ApprovedLeave(db, item.EmployeeId, start, end).AnyAsync(row => row.Id != item.Id, ct) ||
            await db.WorkRequests.AnyAsync(row => row.EmployeeId == item.EmployeeId && row.Id != item.Id &&
                row.Kind == WorkRequestKind.Overtime && row.Status == WorkRequestStatus.Approved &&
                row.ActualStart < end && row.ActualEnd > start, ct))
            throw new RequestRuleException("Giờ thực tế trùng đơn nghỉ hoặc giờ tăng ca thực tế đã xác nhận.");
    }

    public async Task ApplyBalanceAsync(WorkRequest item, decimal change, string actor, CancellationToken ct)
    {
        var row = await db.LeaveBalances.SingleOrDefaultAsync(balance => balance.EmployeeId == item.EmployeeId &&
            balance.Year == item.StartsAt.Year && balance.Unit == item.LeaveUnit, ct);
        if (row is null)
            throw new RequestRuleException("Số dư phép của năm và đơn vị tương ứng không đủ hoặc không hợp lệ.");
        var before = row.Used;
        row.Used = WorkRequestRules.AdjustUsedLeave(row.Granted, before, change);
        db.WorkRequestHistory.Add(new()
        {
            WorkRequest = item,
            LeaveBalance = row,
            ActorId = actor,
            Action = change > 0 ? "Trừ phép" : "Hoàn phép",
            Changes = JsonSerializer.Serialize(new { Before = before, After = row.Used }),
            At = DateTimeOffset.UtcNow
        });
    }

    public static (DateTime Start, DateTime End)? ClipBreak((DateTime Start, DateTime End)? pause,
        DateTime start, DateTime end)
    {
        if (pause is not { } range || range.Start >= end || range.End <= start) return null;
        return (range.Start > start ? range.Start : start, range.End < end ? range.End : end);
    }
}
