using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Services;

namespace NhatTanHRM.Controllers;

public sealed partial class WorkRequestsController
{
    public sealed class ReportFilter
    {
        [StringLength(100)] public string? Keyword { get; set; }
        public int? EmployeeId { get; set; }
        public int? BranchId { get; set; }
        public int? DepartmentId { get; set; }
        public DateOnly? From { get; set; }
        public DateOnly? To { get; set; }
        public int? Month { get; set; }
        public int? Year { get; set; }
        public string? State { get; set; }
        [Range(1, 1000)] public int Page { get; set; } = 1;
    }

    public sealed record OvertimeReportItem(int Id, int EmployeeId, string Code, string Name, string Branch,
        string? Department, DateTime Start, DateTime End, WorkRequestStatus Status, int? Approved, int? Actual, int? Payroll,
        string? Snapshot, DateTime? ApprovedEnd);

    public sealed record OvertimeReportRow(int EmployeeId, string Code, string Name, string Branch, string? Department,
        IReadOnlyList<OvertimeReportItem> Requests, IReadOnlyList<OvertimeRules.Segment> Segments)
    {
        public decimal ConfirmedMinutes => Segments.Sum(item => item.Minutes);
    }

    public sealed record OvertimeReportPage(ReportFilter Filter, DateOnly From, DateOnly To,
        IReadOnlyList<OvertimeReportRow> Rows, int TotalEmployees, int TotalRequests, int AwaitingReview, int ActualConfirmed,
        decimal ConfirmedMinutes);

    [HttpGet]
    public async Task<IActionResult> OvertimeReport([FromQuery] ReportFilter filter, CancellationToken ct)
    {
        var scope = await ScopeAsync(ct);
        if (!scope.CanReview) return Forbid();
        if (!ModelState.IsValid || !ReportDates(filter, out var first, out var last)) return BadRequest("Khoảng thống kê không hợp lệ.");
        var data = await LoadOvertimeReport(scope, filter, first, last, ct);
        if (data is null) return BadRequest("Có hơn 10.000 đơn. Thu hẹp khoảng ngày hoặc bộ lọc.");
        var (requests, employees) = data.Value;
        var visible = Accessible(scope, includeOwn: false).Where(row => row.Kind == WorkRequestKind.Overtime);
        ViewBag.Branches = await db.Branches.AsNoTracking().Where(row => scope.GlobalReview ||
                scope.Admin && row.BranchId == scope.HomeBranch || visible.Any(request => request.BranchId == row.BranchId))
            .InDisplayOrder().ToDictionaryAsync(row => row.BranchId, row => row.BranchName, ct);
        ViewBag.Departments = await db.Departments.AsNoTracking().OrderBy(row => row.DepartmentName)
            .ToDictionaryAsync(row => row.DepartmentId, row => row.DepartmentName, ct);
        return View(new OvertimeReportPage(filter, first, last,
            employees.Skip((filter.Page - 1) * 30).Take(30).ToArray(), employees.Length, requests.Count,
            requests.Count(row => row.Status == WorkRequestStatus.Pending),
            requests.Count(row => row.Status == WorkRequestStatus.Approved && row.Actual.HasValue),
            employees.Sum(row => row.ConfirmedMinutes)));
    }

    [HttpGet]
    public async Task<IActionResult> ExportOvertime([FromQuery] ReportFilter filter, CancellationToken ct)
    {
        var scope = await ScopeAsync(ct);
        if (!scope.CanReview) return Forbid();
        if (!ModelState.IsValid || !ReportDates(filter, out var first, out var last)) return BadRequest("Khoảng thống kê không hợp lệ.");
        var data = await LoadOvertimeReport(scope, filter, first, last, ct);
        if (data is null) return BadRequest("Có hơn 10.000 đơn. Thu hẹp khoảng ngày hoặc bộ lọc.");
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Tổng hợp");
        sheet.Cell(1, 1).Value = $"Tăng ca từ {first:dd/MM/yyyy} đến {last:dd/MM/yyyy}";
        string[] headers = ["STT", "Mã nhân viên", "Họ tên", "Chi nhánh", "Phòng ban", "Số đơn", "Giờ tính lương", "Theo loại và hệ số", "Xác nhận tính lương"];
        for (var col = 0; col < headers.Length; col++) sheet.Cell(2, col + 1).Value = headers[col];
        sheet.Row(2).Style.Font.Bold = true;
        sheet.SheetView.FreezeRows(2);
        var number = 0;
        foreach (var row in data.Value.Employees)
        {
            var index = ++number + 2;
            sheet.Cell(index, 1).Value = number;
            sheet.Cell(index, 2).Value = row.Code;
            sheet.Cell(index, 3).Value = row.Name;
            sheet.Cell(index, 4).Value = row.Branch;
            sheet.Cell(index, 5).Value = row.Department ?? "";
            sheet.Cell(index, 6).Value = row.Requests.Count;
            sheet.Cell(index, 7).Value = row.ConfirmedMinutes / 60m;
            sheet.Cell(index, 8).Value = string.Join(" | ", row.Segments.GroupBy(item => (item.Band, item.Percent))
                .Select(group => $"{OvertimeRules.Label(group.Key.Band!.Value)} ({group.Key.Percent}%): {group.Sum(item => item.Minutes) / 60m:0.####} giờ"));
            sheet.Cell(index, 9).Value = $"{row.Requests.Count(item => item.Snapshot != null)}/{row.Requests.Count} đơn";
        }
        sheet.Columns(1, headers.Length).Width = 20;
        sheet.Column(8).Width = 55;
        sheet.Column(8).Style.Alignment.WrapText = true;
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "tong-hop-tang-ca.xlsx");
    }

    private async Task<(List<OvertimeReportItem> Requests, OvertimeReportRow[] Employees)?> LoadOvertimeReport(
        Scope scope, ReportFilter filter, DateOnly first, DateOnly last, CancellationToken ct)
    {
        var start = first.ToDateTime(TimeOnly.MinValue);
        var end = last.AddDays(1).ToDateTime(TimeOnly.MinValue);
        var now = DateTimeOffset.UtcNow.ToOffset(WorkRequestRules.VietnamOffset).DateTime;
        var query = Accessible(scope, includeOwn: false).AsNoTracking().Where(row => row.Kind == WorkRequestKind.Overtime &&
            row.StartsAt < end && row.EndsAt > start);
        if (filter.EmployeeId is int employee) query = query.Where(row => row.EmployeeId == employee);
        if (filter.BranchId is int branch) query = query.Where(row => row.BranchId == branch);
        if (filter.DepartmentId is int department) query = query.Where(row => row.Employee.DepartmentID == department);
        if (!string.IsNullOrWhiteSpace(filter.Keyword))
        {
            var keyword = filter.Keyword.Trim();
            query = query.Where(row => row.Employee.EmployeeCode.Contains(keyword) ||
                (row.Employee.LastName + " " + row.Employee.FirstName).Contains(keyword));
        }
        query = filter.State switch
        {
            "pending" => query.Where(row => row.Status == WorkRequestStatus.Pending),
            "approved" => query.Where(row => row.Status == WorkRequestStatus.Approved && row.ActualMinutes == null && (row.ApprovedEnd ?? row.EndsAt) > now),
            "waiting" => query.Where(row => row.Status == WorkRequestStatus.Approved && row.ActualMinutes == null && (row.ApprovedEnd ?? row.EndsAt) <= now),
            "actual" => query.Where(row => row.Status == WorkRequestStatus.Approved && row.ActualMinutes != null),
            "payroll" => query.Where(row => row.Status == WorkRequestStatus.Approved && row.OvertimePayrollSnapshot != null),
            "rejected" => query.Where(row => row.Status == WorkRequestStatus.Rejected),
            "cancelled" => query.Where(row => row.Status == WorkRequestStatus.Cancelled),
            _ => query
        };
        var requests = await query.OrderBy(row => row.Branch.SortOrder <= 0 ? int.MaxValue : row.Branch.SortOrder)
            .ThenBy(row => row.BranchId).ThenBy(row => row.Employee.EmployeeCode).ThenByDescending(row => row.StartsAt).ThenBy(row => row.Id)
            .Take(10001).Select(row => new OvertimeReportItem(row.Id, row.EmployeeId, row.Employee.EmployeeCode,
                row.Employee.LastName + " " + row.Employee.FirstName, row.Branch.BranchName,
                row.Employee.Department == null ? null : row.Employee.Department.DepartmentName, row.StartsAt, row.EndsAt, row.Status,
                row.ApprovedMinutes, row.ActualMinutes, row.PayrollMinutes, row.OvertimePayrollSnapshot, row.ApprovedEnd)).ToListAsync(ct);
        if (requests.Count > 10000) return null;
        var groups = requests.GroupBy(row => (row.EmployeeId, row.Code, row.Name, row.Branch, row.Department))
            .Select(group => new OvertimeReportRow(group.Key.EmployeeId, group.Key.Code, group.Key.Name, group.Key.Branch,
                group.Key.Department, group.ToArray(),
                group.Where(row => row.Status == WorkRequestStatus.Approved && row.Snapshot != null)
                    .SelectMany(row => JsonSerializer.Deserialize<OvertimeRules.Segment[]>(row.Snapshot!) ?? [])
                    .Where(row => row.Start < end && row.End > start && row.ConfirmedRate && row.Band.HasValue)
                    .Select(row => row with { Start = row.Start < start ? start : row.Start, End = row.End > end ? end : row.End }).ToArray()))
            .ToArray();
        return (requests, groups);
    }

    private static bool ReportDates(ReportFilter filter, out DateOnly first, out DateOnly last)
    {
        var today = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(WorkRequestRules.VietnamOffset).DateTime);
        first = last = today;
        var year = filter.Year ?? today.Year;
        var month = filter.Month ?? today.Month;
        if (year is < 1900 or > 9998 || month is < 1 or > 12 || filter.State is not (null or "" or "pending" or "approved" or
            "waiting" or "actual" or "payroll" or "rejected" or "cancelled")) return false;
        var firstOfMonth = new DateOnly(year, month, 1);
        first = filter.From ?? firstOfMonth;
        last = filter.To ?? firstOfMonth.AddMonths(1).AddDays(-1);
        return first.Year >= 1900 && last.Year <= 9998 && last.DayNumber - first.DayNumber is >= 0 and <= 365 &&
            filter.From.HasValue == filter.To.HasValue;
    }
}
