using NhatTanHRM.Tests.Shared;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;
using NhatTanHRM.Models.AuthorizationV2;

namespace NhatTanHRM.Tests.Scheduling;

internal static class Suite
{
    public static async Task RunAsync(string[] args)
    {


Check("Bảo vệ tài khoản SuperAdmin khỏi thao tác xóa",
    !SuperAdminProtection.CanDelete(targetIsSuperAdmin: true) &&
    SuperAdminProtection.CanDelete(targetIsSuperAdmin: false));
var branchAccess = AuthorizationV2ScopeFixture.Grant(DataScopeV2.CustomBranches, employee: 42, branches: [7]);
var branchDenied = AuthorizationV2ScopeFixture.Deny(branchAccess);
var ownAccess = AuthorizationV2ScopeFixture.Grant(DataScopeV2.Self, employee: 42);
Check("Phạm vi phân quyền khớp chi nhánh, bản thân và mặc định từ chối",
    branchAccess.Allows(42, 7, null) && !branchAccess.Allows(42, 8, null) &&
    ownAccess.Allows(42, null, null, 42) && !ownAccess.Allows(42, null, null, 43) &&
    branchDenied?.Allows(42, 7, null) != true);
Check("Các tập quyền tương thích V1 không thể cấp quyền khi thiếu quyết định V2",
    !(branchAccess with { V2Scope = null }).Allows(42, 7, null) &&
    branchDenied is null);
Check("Endpoint công việc cá nhân chỉ cho người tạo xóa, kể cả tài khoản quản trị",
    WorkTaskAccess.CanDeletePersonal(42, 42) &&
    !WorkTaskAccess.CanDeletePersonal(42, 43) &&
    !WorkTaskAccess.CanDeletePersonal(null, 42));
Check("Thao tác quản lý công việc theo đúng phạm vi và quyền bị thu hồi",
    WorkTaskAccess.CanManage(branchAccess, 99, 7, null) &&
    !WorkTaskAccess.CanManage(branchAccess, 99, 8, null) &&
    !WorkTaskAccess.CanManage(branchDenied, 99, 7, null) &&
    WorkTaskAccess.CanManage(ownAccess, 42, null, null) &&
    !WorkTaskAccess.CanManage(ownAccess, 43, null, null) &&
    !WorkTaskAccess.CanManage(null, 42, 7, null));
Check("Phạm vi bản thân xem công việc được giao nhưng không xóa công việc của người tạo khác",
    WorkTaskAccess.CanViewManaged(ownAccess, 43, 42, null, null) &&
    !WorkTaskAccess.CanManage(ownAccess, 43, null, null) &&
    !WorkTaskAccess.CanViewManaged(ownAccess, 43, 44, null, null));

var december = new DateOnly(2026, 12, 1);
ScheduleExcelChecks.Run(Check);
var office = Shift("Hành chính", Period("08:00", "17:00", pauses:
    [new("12:00", "13:00", 0, 0, false), new("15:00", "15:15", 0, 0, true)]));
Check("Ca hành chính trừ nghỉ không tính giờ, giữ nghỉ có tính giờ",
    ShiftRules.Validate(office) == 480 && office.WorkCredit is null);

foreach (var (start, end, day, expected) in new[]
{
    ("06:00", "18:00", 0, 720), ("18:00", "06:00", 1, 720),
    ("06:00", "14:00", 0, 480), ("14:00", "22:00", 0, 480),
    ("20:00", "06:00", 1, 600), ("07:00", "13:00", 0, 360), ("17:00", "22:00", 0, 300)
})
{
    Check($"Ca {start}–{end} (+{day})", ShiftRules.Validate(Shift("Ca kiểm thử", Period(start, end, day))) == expected);
}

var split = Shift("Ca gãy", Period("07:00", "13:00"), Period("17:00", "22:00"));
var leaveStart = december.ToDateTime(new TimeOnly(11, 0));
var leaveEnd = december.ToDateTime(new TimeOnly(14, 0));
var partialLeave = new LeaveScheduleCalendar.Entry(1, 10, leaveStart, leaveEnd, "Nghỉ phép");
var partialDays = LeaveScheduleCalendar.Days(partialLeave, december, december).ToArray();
Check("Đơn nghỉ một phần hiện đúng khung giờ trong ngày",
    partialDays is [{ StartMinute: 660, EndMinute: 840, AllDay: false }]);
var overnightLeave = partialLeave with { Start = december.ToDateTime(new TimeOnly(22, 0)),
    End = december.AddDays(1).ToDateTime(new TimeOnly(2, 0)) };
Check("Đơn nghỉ qua đêm tách đúng hai ngày",
    LeaveScheduleCalendar.Days(overnightLeave, december, december.AddDays(1)).ToArray() is
        [{ StartMinute: 1320, EndMinute: 1440 }, { StartMinute: 0, EndMinute: 120 }]);
var allDayLeave = partialLeave with { Start = leaveStart.Date, End = leaveStart.Date.AddDays(3) };
Check("Nghỉ cả ngày hiển thị trong khoảng lịch đang xem và không lấn sang ngày kết thúc",
    LeaveScheduleCalendar.Days(allDayLeave, december.AddDays(2), december.AddDays(3)).ToArray() is [{ AllDay: true }]);
var scheduledOffice = Row(10, december, office);
var afternoonLeave = partialLeave with { Start = december.ToDateTime(new TimeOnly(15, 0)), End = leaveStart.Date.AddDays(1) };
var shortened = LeaveScheduleCalendar.WithLeaveApplied(scheduledOffice, [afternoonLeave]);
Check("Nghỉ từ 15h thay phần ca còn lại và giữ giờ nghỉ trong phần làm",
    shortened is { WorkMinutes: 360 } && ShiftRules.Read(shortened.Configuration!).Periods is
        [{ Start: "08:00", End: "15:00", Breaks.Length: 1 }]);
Check("Nghỉ ở giữa ca để lại hai khung làm",
    LeaveScheduleCalendar.WithLeaveApplied(scheduledOffice, [partialLeave]) is { WorkMinutes: 360 } splitDay &&
    ShiftRules.Read(splitDay.Configuration!).Periods is [{ Start: "08:00", End: "11:00" }, { Start: "14:00", End: "17:00" }]);
Check("Nghỉ cả ngày ẩn ca và bỏ đơn phục hồi ca gốc",
    LeaveScheduleCalendar.WithLeaveApplied(scheduledOffice, [allDayLeave]) is null &&
    ReferenceEquals(scheduledOffice, LeaveScheduleCalendar.WithLeaveApplied(scheduledOffice, [])) &&
    ShiftRules.Read(scheduledOffice.Configuration!).Periods.Single().End == "17:00");
var calendarNight = Row(10, december, Shift("Ca đêm", Period("20:00", "06:00", 1)));
var clippedNight = LeaveScheduleCalendar.WithLeaveApplied(calendarNight, [overnightLeave]);
Check("Cắt ca qua đêm giữ đúng ngày của phần làm còn lại",
    clippedNight is { WorkMinutes: 360 } && ShiftRules.Read(clippedNight.Configuration!).Periods is
        [{ Start: "20:00", End: "22:00", EndDay: 0 }, { Start: "02:00", End: "06:00", StartDay: 1, EndDay: 1 }]);
var calendarOvertime = new OvertimeScheduleCalendar.Entry(2, 10, overnightLeave.Start, overnightLeave.End,
    overnightLeave.Start.AddMinutes(90), 60);
Check("Tăng ca trên lịch tách đúng ngày và bỏ giờ nghỉ thực tế",
    OvertimeScheduleCalendar.Days(calendarOvertime, december, december.AddDays(1)).ToArray() is
        [{ StartMinute: 1320, EndMinute: 1410 }, { StartMinute: 30, EndMinute: 120 }]);
var calendarRequests = new[] {
    new WorkRequest { Id = 1, Kind = WorkRequestKind.Overtime, Status = WorkRequestStatus.Approved, ApprovedStart = overnightLeave.Start,
        ApprovedEnd = overnightLeave.End, ApprovedMinutes = 180 },
    new WorkRequest { Id = 2, Kind = WorkRequestKind.Overtime, Status = WorkRequestStatus.Approved },
    new WorkRequest { Id = 3, Kind = WorkRequestKind.Overtime, Status = WorkRequestStatus.Cancelled, ApprovedStart = overnightLeave.Start,
        ApprovedEnd = overnightLeave.End, ApprovedMinutes = 180 }
};
Check("Lịch chỉ nhận tăng ca đã duyệt và còn hiệu lực",
    OvertimeScheduleCalendar.Approved(calendarRequests.AsQueryable(), december, december.AddDays(1))
        .Select(row => row.Id).SequenceEqual([1]));
Check("Đơn nghỉ không có lịch có thể duyệt số lượng xác nhận",
    WorkRequestRules.LeaveQuantity(RequestUnit.Hour, false, (0, 0, null), 2m, leaveStart, leaveEnd) == 2m &&
    WorkRequestRules.LeaveQuantity(RequestUnit.Day, true, (0, 0, null), 1m, leaveStart.Date, leaveStart.Date.AddDays(2)) == 1m);
RejectRequest("Thiếu lịch không mặc định mọi giờ đều được duyệt",
    () => WorkRequestRules.LeaveQuantity(RequestUnit.Hour, false, (0, 0, null), null, leaveStart, leaveEnd));
RejectRequest("Số giờ duyệt thiếu lịch không vượt khoảng đăng ký",
    () => WorkRequestRules.LeaveQuantity(RequestUnit.Hour, false, (0, 0, null), 4m, leaveStart, leaveEnd));
var leaveImpact = WorkRequestRules.LeaveImpact([Row(1, december, office)], leaveStart, leaveEnd);
Check("Nghỉ một phần ca loại trừ thời gian nghỉ giữa ca không tính giờ",
    leaveImpact.Minutes == 120 && WorkRequestRules.LeaveQuantity(RequestUnit.Hour, false, leaveImpact, null) == 2);
Check("Nghỉ một phần ca theo ngày dùng số lượng do người duyệt xác nhận",
    WorkRequestRules.LeaveQuantity(RequestUnit.Day, false, leaveImpact, .25m) == .25m);
RejectRequest("Nghỉ một phần ca theo ngày yêu cầu người duyệt xác nhận",
    () => WorkRequestRules.LeaveQuantity(RequestUnit.Day, false, leaveImpact, null));
RejectRequest("Không quy đổi số công nếu lịch chưa cấu hình",
    () => WorkRequestRules.LeaveQuantity(RequestUnit.WorkCredit, true, leaveImpact, 1m));
var multiDay = WorkRequestRules.Interval(new WorkRequestForm
    { Kind = WorkRequestKind.Leave, From = december, To = december.AddDays(2) });
Check("Để trống cả hai giờ mặc định nghỉ cả ngày",
    multiDay.Start == december.ToDateTime(TimeOnly.MinValue) && multiDay.End == december.AddDays(3).ToDateTime(TimeOnly.MinValue));
var timedLeaveForm = new WorkRequestForm { Kind = WorkRequestKind.Leave, From = december, To = december, StartTime = new(11, 0) };
RejectRequest("Chỉ nhập một giờ không chuyển thành nghỉ cả ngày", () => WorkRequestRules.Interval(timedLeaveForm));
timedLeaveForm.EndTime = new(14, 0);
Check("Nhập đủ hai giờ thì dùng khoảng giờ nghỉ", !timedLeaveForm.IsFullDayLeave &&
    WorkRequestRules.Interval(timedLeaveForm) == (leaveStart, leaveEnd));
var multiImpact = WorkRequestRules.LeaveImpact(
    [Row(1, december, office), Row(1, december.AddDays(2), split)], multiDay.Start, multiDay.End);
Check("Nghỉ nhiều ngày chỉ tính ngày có giờ làm đã công bố",
    multiImpact.Days == 2 && multiImpact.Minutes == 1140 &&
    WorkRequestRules.LeaveQuantity(RequestUnit.Day, true, multiImpact, null) == 2);
var overnightImpact = WorkRequestRules.LeaveImpact(
    [Row(1, december.AddDays(-1), Shift("Ca đêm", Period("20:00", "06:00", 1))), Row(1, december, office)],
    multiDay.Start, multiDay.Start.AddDays(1));
Check("Nghỉ trọn ngày tính cả phần ca qua đêm chạm ngày nghỉ, nhưng chỉ một ngày",
    overnightImpact.Minutes == 840 && overnightImpact.Days == 1);
Check("Duyệt và hủy đơn đã duyệt chuyển trạng thái và hoàn số dư",
    WorkRequestRules.Decision(WorkRequestStatus.Pending, "approve", true) == WorkRequestStatus.Approved &&
    WorkRequestRules.Decision(WorkRequestStatus.Approved, "cancel", true) == WorkRequestStatus.Cancelled &&
    WorkRequestRules.AdjustUsedLeave(10, WorkRequestRules.AdjustUsedLeave(10, 1, 2), -2) == 1);
RejectRequest("Chặn duyệt lại để tránh trừ phép hai lần",
    () => WorkRequestRules.Decision(WorkRequestStatus.Approved, "approve", true));
RejectRequest("Chặn hủy lại để tránh hoàn phép hai lần",
    () => WorkRequestRules.Decision(WorkRequestStatus.Cancelled, "cancel", true));
RejectRequest("Từ chối nếu số dư không đủ", () => WorkRequestRules.AdjustUsedLeave(10, 9, 2));
var overtime = WorkRequestRules.Interval(new WorkRequestForm { Kind = WorkRequestKind.Overtime, From = december,
    To = december.AddDays(1), StartTime = new(22, 0), EndTime = new(1, 0) });
Check("Tăng ca qua đêm và giờ thực tế khác giờ đăng ký", (overtime.End - overtime.Start).TotalMinutes == 180 &&
    WorkRequestRules.ActualOvertimeMinutes(overtime.Start.AddMinutes(10), overtime.End.AddMinutes(-15), 25) == 130);
RejectRequest("Tăng ca không chấp nhận hai lượt chấm công cùng giờ",
    () => WorkRequestRules.ActualOvertimeMinutes(overtime.Start, overtime.Start, 0));

Check("Hệ số chấp nhận dấu phẩy thập phân và giá trị lớn", OvertimeRules.TryParsePercent("175,5", out var percent) &&
    percent == 175.5m && OvertimeRules.TryParsePercent("123456789012.5", out _));
Check("Hệ số từ chối số âm, rỗng và cú pháp trộn dấu", !OvertimeRules.TryParsePercent("-1", out _) &&
    !OvertimeRules.TryParsePercent("", out _) && !OvertimeRules.TryParsePercent("1,23.4", out _));
var rate = new OvertimeRateVersion { Id = 1, EffectiveFrom = december, RegularDay = 150, RegularNightAfterDay = 210,
    RegularNight = 200, HolidayNight = 390, ConfirmedForPayroll = true };
var draftRate = new OvertimeRateVersion { Id = 2, EffectiveFrom = december.AddDays(1), RegularNightAfterDay = 215,
    HolidayNight = 400, ConfirmedForPayroll = false };
var at20 = december.ToDateTime(new TimeOnly(20, 0));
var at01 = december.AddDays(1).ToDateTime(new TimeOnly(1, 0));
var at22 = at20.AddHours(2);
var days = new Dictionary<DateOnly, OvertimeDayType> { [december] = OvertimeDayType.Regular, [december.AddDays(1)] = OvertimeDayType.Regular };
var splitNight = OvertimeRules.Split(at20, at01, null, days, [rate, draftRate], [], []);
Check("Tách lúc 22h và nửa đêm, mang căn cứ tăng ca ban ngày qua đêm",
    splitNight.Minutes == 300 && splitNight.Segments.Select(row => row.Band).SequenceEqual(
        [OvertimeBand.RegularDay, OvertimeBand.RegularNightAfterDay, OvertimeBand.RegularNightAfterDay]));
Check("Hiệu lực mới tính đúng sau nửa đêm và giữ trạng thái chưa xác nhận",
    splitNight.Segments[^1] is { RateVersion: 2, Percent: 215, ConfirmedRate: false });
RejectRequest("Tiền lương không dùng phiên bản chưa xác nhận",
    () => OvertimeRules.PayrollLine(splitNight.Segments[^1], 40000));
Check("Công thức decimal tính 40.000 × 3 × 150% bằng 180.000",
    OvertimeRules.PayrollLine(new(at20, at20.AddHours(3), OvertimeBand.RegularDay, 150, 1, true), 40000).Amount == 180000);
days[december.AddDays(1)] = OvertimeDayType.Holiday;
var pause = OvertimeRules.Break(at20, at01, at22.AddMinutes(-15), 30);
var holidayNight = OvertimeRules.Split(at20, at01, pause, days, [rate], [], [(at20, at20.AddMinutes(15))]);
Check("Tách ngày lễ, bỏ phút nghỉ và phát hiện trùng ca",
    holidayNight.Minutes == 270 && holidayNight.OverlapsShift &&
    holidayNight.Segments[^1] is { Band: OvertimeBand.HolidayNight, Percent: 390 });
days.Remove(december.AddDays(1));
Check("Thiếu lịch ngày kế tiếp được đánh dấu cần kiểm tra",
    OvertimeRules.Split(at20, at01, null, days, [rate], [], []).MissingDay);
var onlyNight = OvertimeRules.Split(at22, at01.AddHours(-2), null, days, [rate], [], []);
Check("Phân biệt ngày thường ban đêm chưa có tăng ca ban ngày",
    onlyNight.Segments[0] is { Band: OvertimeBand.RegularNight, Percent: 200 });
var restMorning = december.ToDateTime(new TimeOnly(5, 0));
var rest = OvertimeRules.Split(restMorning, restMorning.AddHours(2), null,
    new Dictionary<DateOnly, OvertimeDayType> { [december] = OvertimeDayType.Rest }, [rate], [], []);
Check("Ngày nghỉ theo lịch tách lúc 06h", rest.Segments.Select(row => row.Band)
    .SequenceEqual([OvertimeBand.RestNight, OvertimeBand.RestDay]));
Check("Tiền tăng ca khi hệ số thập phân giữ độ chính xác", OvertimeRules.CalculatePay(40000m, 90m, 175.5m) == 105300m);

using (var database = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer().Options,
    new HttpContextAccessor()))
{
    Check("Truy vấn bảng công chỉ đọc đơn nghỉ đã duyệt", WorkRequestRules.ApprovedLeave(database, 1,
        multiDay.Start, multiDay.End).ToQueryString().Contains("[Status] = 1"));
    Check("Snapshot khớp model nghỉ phép và tăng ca", !database.Database.HasPendingModelChanges());
    var departmentScope = RequestApprovalAccess.InScope(database, 10, null, false, false, false).ToQueryString();
    var directorScope = RequestApprovalAccess.InScope(database, 10, null, true, false, false).ToQueryString();
    Check("Phạm vi người duyệt dùng phân công phòng ban, và Giám đốc vẫn không tự duyệt",
        departmentScope.Contains("[DepartmentRequestReviewer]") && departmentScope.Contains("[DepartmentID]") &&
        directorScope.Contains("[EmployeeId] <>") && !directorScope.Contains("[DepartmentRequestReviewer]"));
    var assignment = database.Model.FindEntityType(typeof(DepartmentRequestReviewer))!;
    Check("Mỗi phòng ban có nhiều người duyệt và chống phân công trùng",
        assignment.FindPrimaryKey()!.Properties.Select(field => field.Name).SequenceEqual(["DepartmentId", "EmployeeId"]));
    var from = database.Database.GetMigrations().Single(id => id.EndsWith("_AddAttendanceReceiptDiagnostics", StringComparison.Ordinal));
    var to = database.Database.GetMigrations().Single(id => id.EndsWith("_AddLeaveAndOvertimeRequests", StringComparison.Ordinal));
    var sql = database.GetService<IMigrator>().GenerateScript(from, to, MigrationsSqlGenerationOptions.Idempotent);
    Check("Migration đơn giản hóa chỉ bổ sung bảng mới",
        new[] { "LeaveTypes", "LeaveBalances", "WorkRequests", "WorkRequestHistory" }.All(table => sql.Contains($"CREATE TABLE [{table}]")) &&
        !sql.Contains("DROP TABLE") && !sql.Contains("ALTER TABLE [Employees]") && !sql.Contains("ALTER TABLE [WorkSchedules]"));
    var labels = database.Database.GetMigrations().Single(id => id.EndsWith("_AddOvertimeTypeLabels", StringComparison.Ordinal));
    var overtimeMigration = database.Database.GetMigrations().Single(id => id.EndsWith("_CompleteOvertimeWorkflow", StringComparison.Ordinal));
    var overtimeSql = database.GetService<IMigrator>().GenerateScript(labels, overtimeMigration, MigrationsSqlGenerationOptions.Idempotent);
    Check("Migration tăng ca thêm danh mục dùng chung và phiên bản hệ số, giữ dữ liệu cũ", 
        overtimeSql.Contains("CREATE TABLE [CompanyHolidays]") && overtimeSql.Contains("CREATE TABLE [OvertimeRateVersions]") &&
        overtimeSql.Contains("ALTER TABLE [WorkRequests] ADD [OvertimePayrollSnapshot]") &&
        !overtimeSql.Contains("DROP TABLE") && !overtimeSql.Contains("DROP COLUMN"));
}

static void RejectRequest(string title, Action run)
{
    try { run(); }
    catch (RequestRuleException) { Check(title, true); return; }
    Check(title, false);
}

Check("Ca gãy có tổng 11 giờ", ShiftRules.Validate(split) == 660);
Reject("Khung giờ trùng nhau", () => ShiftRules.Validate(Shift("Trùng", Period("08:00", "12:00"), Period("11:59", "14:00"))));
Reject("Khoảng nghỉ ngoài giờ", () => ShiftRules.Validate(Shift("Nghỉ sai", Period("08:00", "12:00", pauses:
    [new("11:00", "13:00", 0, 0, false)]))));
Reject("Khoảng nghỉ trùng nhau", () => ShiftRules.Validate(Shift("Nghỉ trùng", Period("08:00", "17:00", pauses:
    [new("12:00", "13:00", 0, 0, false), new("12:30", "14:00", 0, 0, true)]))));

var night = Row(1, december, Shift("Ca đêm", Period("20:00", "06:00", 1)));
var early = Row(1, december.AddDays(1), Shift("Ca sớm", Period("05:59", "08:00")));
var morning = Row(1, december.AddDays(1), Shift("Ca sáng", Period("06:00", "14:00")));
Check("Phát hiện trùng qua đêm theo cả hai chiều", WorkScheduleRules.Conflicts(night, early) &&
    WorkScheduleRules.Conflicts(early, night));
Check("Cho phép hai ca nối tiếp đúng giờ", !WorkScheduleRules.Conflicts(night, morning));
Check("Lịch hôm nay gồm ca qua đêm bắt đầu từ hôm trước",
    WorkScheduleRules.OccursOn(night, december.AddDays(1)) && !WorkScheduleRules.OccursOn(night, december.AddDays(2)));
Check("Ngày nghỉ xung đột với ca qua đêm", WorkScheduleRules.Conflicts(night,
    new WorkSchedule { EmployeeId = 1, WorkDate = december.AddDays(1), IsDayOff = true }));
Check("Cho phép xếp ca nằm giữa hai đoạn của ca gãy", !WorkScheduleRules.Conflicts(Row(1, december, split),
    Row(1, december, Shift("Giữa ca", Period("13:00", "17:00")))));

var longDispatch = Shift("Điều động dài ngày", Period("08:00", "12:00", 10)) with { IsDispatch = true };
Reject("Ca mẫu không thể dùng cấu hình điều động để vượt giới hạn", () => ShiftRules.Validate(longDispatch));
var dispatch = new WorkSchedule
{
    EmployeeId = 1,
    WorkDate = december,
    Configuration = JsonSerializer.Serialize(longDispatch, ShiftRules.Json),
    WorkMinutes = ShiftRules.Validate(longDispatch, allowLongDispatch: true)
};
var laterShift = Row(1, december.AddDays(10), office);
Check("Điều động xuất hiện và phát hiện trùng ca sau hơn 6 ngày",
    dispatch.WorkMinutes == 10 * 1440 + 240 && WorkScheduleRules.OccursOn(dispatch, laterShift.WorkDate) &&
    WorkScheduleRules.ConflictDates(laterShift, dispatch) && WorkScheduleRules.Conflicts(laterShift, dispatch));
var dispatchConflict = new WorkSchedulePlanner.Plan([], []);
WorkSchedulePlanner.PlanCell(dispatchConflict, new ScheduleCell(1, december), "append", [], [laterShift], [dispatch]);
Check("Xếp điều động dài ngày bỏ qua ca trùng ở tương lai",
    dispatchConflict.Changes.Count == 0 && dispatchConflict.Warnings.Count == 1);

var weekdays = WorkScheduleRules.Dates(new ScheduleCommand
{
    Start = december, End = december.AddDays(30), Repeat = "days", Days = [1, 2, 3, 4, 5]
});
Check("Lặp thứ 2–6, gồm cả hai đầu nếu phù hợp",
    weekdays.Length == 23 && weekdays[0] == december && weekdays[^1] == december.AddDays(30));
var alternate = WorkScheduleRules.Dates(new ScheduleCommand
{
    Start = december, End = december.AddDays(4), Repeat = "daily", Interval = 2
});
Check("Lặp cách ngày", alternate.SequenceEqual(new[] { december, december.AddDays(2), december.AddDays(4) }));
var fortnight = WorkScheduleRules.Dates(new ScheduleCommand
{
    Start = december, End = december.AddDays(28), Repeat = "weekly", Interval = 2
});
Check("Lặp cách tuần", fortnight.SequenceEqual(new[] { december, december.AddDays(14), december.AddDays(28) }));
Check("Chu kỳ xoay ca quay về đầu và áp dụng vị trí bắt đầu",
    WorkScheduleRules.CycleDay(december, december, 21, 7) == 7 &&
    WorkScheduleRules.CycleDay(december.AddDays(14), december, 21, 7) == 0);
var sundays = WorkScheduleRules.Dates(new ScheduleCommand
{
    Start = new(2026, 11, 29), End = new(2026, 12, 14), Repeat = "days", Interval = 2, Days = [0, 1]
});
Check("Các thứ được chọn dùng tuần bắt đầu từ thứ Hai", sundays.SequenceEqual(new[]
{
    new DateOnly(2026, 11, 29), new DateOnly(2026, 12, 7), new DateOnly(2026, 12, 13)
}));
Reject("Lịch lặp phải có ngày kết thúc", () => WorkScheduleRules.Dates(new ScheduleCommand
{
    Start = december, Repeat = "daily"
}));

var bulk = new WorkSchedulePlanner.Plan([], []);
var employeeSchedules = new Dictionary<int, List<WorkSchedule>> { [1] = [night], [2] = [] };
foreach (var employee in employeeSchedules.Keys)
foreach (var date in alternate)
{
    var proposal = Row(employee, date, office);
    WorkSchedulePlanner.PlanCell(bulk, new ScheduleCell(employee, date), "skip",
        employeeSchedules[employee].Where(row => row.WorkDate == date).ToArray(),
        employeeSchedules[employee], [proposal]);
}
Check("Phân ca hàng loạt nhiều người, nhiều ngày và mặc định giữ lịch", bulk.Changes.Count == 5 &&
    bulk.Warnings.Count == 1 && employeeSchedules[1].Contains(night));
var conflict = new WorkSchedulePlanner.Plan([], []);
WorkSchedulePlanner.PlanCell(conflict, new ScheduleCell(1, early.WorkDate), "append", [], [night], [early]);
Check("Thêm hàng loạt phát hiện trùng với ca ngày trước", conflict.Changes.Count == 0 && conflict.Warnings.Count == 1);
var replace = new WorkSchedulePlanner.Plan([], []);
var current = new List<WorkSchedule> { night };
WorkSchedulePlanner.PlanCell(replace, new ScheduleCell(1, december), "replace", [night], current, [Row(1, december, office)]);
Check("Thay thế có cả bản ghi trước và sau", replace.Changes.Count == 2 && !current.Contains(night));
var locked = new WorkSchedulePlanner.Plan([], []);
night.Status = WorkScheduleStatus.Locked;
WorkSchedulePlanner.PlanCell(locked, new ScheduleCell(1, december), "replace", [night], [night], [Row(1, december, office)]);
Check("Thay thế giữ nguyên lịch đã khóa", locked.Changes.Count == 0 && locked.Warnings.Count == 2);
var confirmation = bulk.Confirmation;
Check("Cùng kế hoạch cho cùng mã xác nhận", confirmation == bulk.Confirmation);
bulk.Warnings.Add("Có thay đổi");
Check("Thay đổi bản xem trước làm đổi mã xác nhận", confirmation != bulk.Confirmation);

var snapshot = Row(3, december, office);
var renamed = office with { Name = "Hành chính mới", WorkCredit = 1m };
Check("Bản sao lịch độc lập với ca nguồn", renamed.Name != ShiftRules.Read(snapshot.Configuration!).Name &&
    ShiftRules.Read(snapshot.Configuration!).WorkCredit is null);
Console.WriteLine("Tất cả kiểm tra nghiệp vụ lịch làm việc đều đạt.");

static ShiftPeriod Period(string start, string end, int day = 0, ShiftBreak[]? pauses = null) =>
    new(start, end, 0, day, true, true, pauses ?? []);

static ShiftConfiguration Shift(string name, params ShiftPeriod[] periods) =>
    new(name, null, "#dc2626", null, 0, 0, 0, 0, 0, 0, periods);

static WorkSchedule Row(int employee, DateOnly date, ShiftConfiguration shift) => new()
{
    EmployeeId = employee, WorkDate = date, Configuration = JsonSerializer.Serialize(shift, ShiftRules.Json),
    WorkMinutes = ShiftRules.Validate(shift)
};

static void Check(string name, bool condition)
{
    if (!condition)
        throw new InvalidOperationException(name);
    Console.WriteLine($"PASS {name}");
}

static void Reject(string name, Action action)
{
    try { action(); }
    catch (ArgumentException) { Console.WriteLine($"PASS {name}"); return; }
    throw new InvalidOperationException(name);
}

    }
}

