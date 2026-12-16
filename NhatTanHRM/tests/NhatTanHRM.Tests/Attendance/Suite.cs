using System.Reflection;
using System.Xml.Linq;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using NhatTanHRM.Controllers;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Services;
using NhatTanHRM.ISUP.Worker;
using NhatTanHRM.Tests.Attendance;
using NhatTanHRM.Models.AuthorizationV2;
using NhatTanHRM.Services.AuthorizationV2;
using NhatTanHRM.Services.AuthorizationV2.Endpoints;

namespace NhatTanHRM.Tests.Attendance;

internal static class Suite
{
    public static async Task RunAsync(string[] args)
    {


AttendanceMatchingAuditChecks.Run(Check);
AttendanceClosingRosterChecks.Run(Check);
AttendanceClosingCursorJsonChecks.Run(Check);
BranchOrderingChecks.Run(Check);
ApprovalSkipPolicyChecks.Run(Check);

var nightShift = new ShiftConfiguration("Ca đêm", null, "#334155", 1m, 0, 0, 15, 30, 0, 0,
    [new ShiftPeriod("22:00", "08:00", 0, 1, true, true,
        [new ShiftBreak("02:00", "02:30", 1, 1, false)])]);
var nightSchedule = new WorkSchedule { Id = 42, WorkDate = new DateOnly(2026, 12, 1),
    Configuration = System.Text.Json.JsonSerializer.Serialize(nightShift, ShiftRules.Json), WorkMinutes = 570 };
var nightResult = PersonalAttendanceCalculator.Calculate([nightSchedule],
    [new DateTimeOffset(2026, 12, 1, 22, 30, 0, TimeSpan.FromHours(7)),
     new DateTimeOffset(2026, 12, 2, 8, 0, 0, TimeSpan.FromHours(7))],
    [(new DateTime(2026, 12, 1, 22, 0, 0), new DateTime(2026, 12, 1, 22, 30, 0))]).Single();
Check(nightResult.WorkDate == new DateOnly(2026, 12, 1) && nightResult.CheckOut?.Day == 2 &&
    nightResult.WorkedMinutes == 540 && nightResult.LateMinutes == 0 && nightResult.ApprovedLateMinutes == 30 &&
    nightResult.ActualCredit == 540m / 570m, "Ca đêm ghép chấm sau nửa đêm, trừ nghỉ không tính công và đơn đi muộn đã duyệt.");
var earlyResult = PersonalAttendanceCalculator.Calculate([nightSchedule],
    [new DateTimeOffset(2026, 12, 1, 21, 45, 0, TimeSpan.FromHours(7)),
     new DateTimeOffset(2026, 12, 2, 7, 30, 0, TimeSpan.FromHours(7))],
    [(new DateTime(2026, 12, 2, 7, 30, 0), new DateTime(2026, 12, 2, 8, 0, 0))]).Single();
Check(earlyResult.EarlyArrivalMinutes == 15 && earlyResult.EarlyMinutes == 0 &&
    earlyResult.ApprovedEarlyMinutes == 30 && earlyResult.WorkedMinutes == 540,
    "Ca đêm báo đến sớm, trừ đơn về sớm đã duyệt và không tính phút ngoài ca.");
var originalIn = new DateTimeOffset(2026, 12, 1, 22, 30, 0, TimeSpan.FromHours(7));
var originalOut = new DateTimeOffset(2026, 12, 2, 8, 0, 0, TimeSpan.FromHours(7));
var completePeriod = PersonalAttendanceCalculator.Calculate([nightSchedule],
    [new DateTimeOffset(2026, 12, 1, 22, 0, 0, TimeSpan.FromHours(7)), originalOut], []).Single().Periods.Single();
var missingPeriod = PersonalAttendanceCalculator.Calculate([nightSchedule],
    [new DateTimeOffset(2026, 12, 1, 22, 0, 0, TimeSpan.FromHours(7))], []).Single().Periods.Single();
var missingCheckInPeriod = PersonalAttendanceCalculator.Calculate([nightSchedule], [originalOut], []).Single().Periods.Single();
var missingBothPeriod = PersonalAttendanceCalculator.Calculate([nightSchedule], [], []).Single().Periods.Single();
var latePeriod = PersonalAttendanceCalculator.Calculate([nightSchedule], [originalIn, originalOut], []).Single().Periods.Single();
var earlyActionSchedule = new WorkSchedule { Id = nightSchedule.Id, WorkDate = nightSchedule.WorkDate,
    Configuration = System.Text.Json.JsonSerializer.Serialize(nightShift with { CheckOutBefore = 30 }, ShiftRules.Json),
    WorkMinutes = nightSchedule.WorkMinutes };
var earlyPeriod = PersonalAttendanceCalculator.Calculate([earlyActionSchedule],
    [new DateTimeOffset(2026, 12, 1, 22, 0, 0, TimeSpan.FromHours(7)),
     new DateTimeOffset(2026, 12, 2, 7, 30, 0, TimeSpan.FromHours(7))], []).Single().Periods.Single();
Check(AttendanceExplanationActions.For(completePeriod) == AttendanceExplanationAction.None &&
    AttendanceExplanationActions.For(missingPeriod) == AttendanceExplanationAction.MakeUpPunch &&
    AttendanceExplanationActions.For(missingCheckInPeriod) == AttendanceExplanationAction.MakeUpPunch &&
    AttendanceExplanationActions.For(missingBothPeriod) == AttendanceExplanationAction.MakeUpPunch &&
    AttendanceExplanationActions.For(latePeriod) == AttendanceExplanationAction.Explain &&
    AttendanceExplanationActions.For(earlyPeriod) == AttendanceExplanationAction.Explain,
    "Chỉ khung thiếu lượt chấm hoặc đi muộn, về sớm mới có thao tác phù hợp.");
var approvedIn = new DateTimeOffset(2026, 12, 1, 22, 0, 0, TimeSpan.FromHours(7));
var adjustment = new AttendancePeriodAdjustment(101, WorkRequestStatus.Approved, nightSchedule.Id, 0,
    new DateTime(2026, 12, 1, 22, 0, 0), new DateTime(2026, 12, 2, 8, 0, 0),
    originalIn, originalOut, approvedIn, null, false, false,
    AttendanceExplanationFingerprint.Of(nightSchedule.Configuration!), "Máy chấm sai giờ vào");
var originalPunches = new[] { originalIn, originalOut };
var pending = PersonalAttendanceCalculator.Calculate([nightSchedule], originalPunches, [],
    [adjustment with { Status = WorkRequestStatus.Pending }]).Single();
var rejected = PersonalAttendanceCalculator.Calculate([nightSchedule], originalPunches, [],
    [adjustment with { Status = WorkRequestStatus.Rejected }]).Single();
var approved = PersonalAttendanceCalculator.Calculate([nightSchedule], originalPunches, [], [adjustment]).Single();
Check(pending.WorkedMinutes == 540 && rejected.WorkedMinutes == 540 && approved.WorkedMinutes == 570 &&
    approved.Periods[0].OriginalCheckIn == originalIn && approved.CheckIn == approvedIn &&
    approved.Periods[0].ExplanationReason == "Máy chấm sai giờ vào",
    "Chỉ giải trình đã duyệt thay giờ hiệu lực của đúng khung ca, giữ giờ gốc.");
var conflicting = PersonalAttendanceCalculator.Calculate([nightSchedule], originalPunches, [],
    [adjustment with { OriginalCheckIn = approvedIn }]).Single();
Check(conflicting.RequiresReview && conflicting.ActualCredit is null && conflicting.CheckIn == originalIn,
    "Dữ liệu máy bổ sung sau giải trình được phát hiện, không áp dụng giờ điều chỉnh cũ.");
var exempt = PersonalAttendanceCalculator.Calculate([nightSchedule], originalPunches, [],
    [adjustment with { ApprovedCheckIn = null, ExcuseLateArrival = true }]).Single();
Check(exempt.LateMinutes == 0 && exempt.WorkedMinutes == 540,
    "Miễn đi muộn không cộng thêm phút làm việc.");
var earlyShift = nightShift with { CheckOutBefore = 30 };
var earlySchedule = new WorkSchedule { Id = nightSchedule.Id, WorkDate = nightSchedule.WorkDate,
    Configuration = System.Text.Json.JsonSerializer.Serialize(earlyShift, ShiftRules.Json), WorkMinutes = nightSchedule.WorkMinutes };
var exemptEarly = PersonalAttendanceCalculator.Calculate([earlySchedule],
    [originalIn, new DateTimeOffset(2026, 12, 2, 7, 30, 0, TimeSpan.FromHours(7))], [],
    [adjustment with { OriginalCheckOut = new DateTimeOffset(2026, 12, 2, 7, 30, 0, TimeSpan.FromHours(7)),
        ApprovedCheckIn = null, ExcuseEarlyDeparture = true,
        ScheduleFingerprint = AttendanceExplanationFingerprint.Of(earlySchedule.Configuration!) }]).Single();
Check(exemptEarly.EarlyMinutes == 0 && exemptEarly.WorkedMinutes == 510,
    "Miễn về sớm không cộng thêm phút làm việc.");
var changedSchedule = PersonalAttendanceCalculator.Calculate([nightSchedule], originalPunches, [],
    [adjustment with { ScheduleFingerprint = "changed" }]).Single();
Check(changedSchedule.RequiresReview && changedSchedule.CheckIn == originalIn,
    "Lịch thay đổi sau khi duyệt phải được kiểm tra lại.");
var splitShift = nightShift with { Name = "Ca tách", Periods = [
    new ShiftPeriod("07:00", "13:00", 0, 0, true, true, []),
    new ShiftPeriod("17:00", "22:00", 0, 0, true, true, [])] };
var splitSchedule = new WorkSchedule { Id = 43, WorkDate = new DateOnly(2026, 12, 1),
    Configuration = System.Text.Json.JsonSerializer.Serialize(splitShift, ShiftRules.Json), WorkMinutes = 660 };
var splitPunches = new[] {
    new DateTimeOffset(2026, 12, 1, 7, 30, 0, TimeSpan.FromHours(7)),
    new DateTimeOffset(2026, 12, 1, 13, 0, 0, TimeSpan.FromHours(7)),
    new DateTimeOffset(2026, 12, 1, 17, 0, 0, TimeSpan.FromHours(7)),
    new DateTimeOffset(2026, 12, 1, 22, 0, 0, TimeSpan.FromHours(7)) };
var splitAdjustment = new AttendancePeriodAdjustment(102, WorkRequestStatus.Approved, 43, 0,
    new DateTime(2026, 12, 1, 7, 0, 0), new DateTime(2026, 12, 1, 13, 0, 0),
    splitPunches[0], splitPunches[1], new DateTimeOffset(2026, 12, 1, 7, 0, 0, TimeSpan.FromHours(7)),
    null, false, false, AttendanceExplanationFingerprint.Of(splitSchedule.Configuration!));
var splitResult = PersonalAttendanceCalculator.Calculate([splitSchedule], splitPunches, [], [splitAdjustment]).Single();
Check(splitResult.Periods.Count == 2 && splitResult.Periods[0].WorkedMinutes == 360 &&
    splitResult.Periods[1].WorkedMinutes == 300 && splitResult.Periods[1].CheckIn == splitPunches[2],
    "Giải trình khung đầu ca tách không thay đổi khung sau.");
var midnightShift = nightShift with { Name = "Ca kết thúc nửa đêm", Periods = [
    new ShiftPeriod("18:00", "00:00", 0, 1, true, true, [])] };
var midnightSchedule = new WorkSchedule { Id = 44, WorkDate = new DateOnly(2026, 12, 1),
    Configuration = System.Text.Json.JsonSerializer.Serialize(midnightShift, ShiftRules.Json), WorkMinutes = 360 };
var midnightResult = PersonalAttendanceCalculator.Calculate([midnightSchedule], [
    new DateTimeOffset(2026, 12, 1, 18, 0, 0, TimeSpan.FromHours(7)),
    new DateTimeOffset(2026, 12, 2, 0, 0, 0, TimeSpan.FromHours(7))], []).Single();
Check(midnightResult.CheckOut?.Hour == 0 && midnightResult.CheckOut?.Day == 2 && midnightResult.WorkedMinutes == 360,
    "Lượt chấm đúng 00:00 thuộc ca bắt đầu ngày hôm trước.");
var fileRoot = Path.Combine(AppContext.BaseDirectory, "work-request-attachment-check");
var fileConfig = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
    { ["WorkRequests:AttachmentStoragePath"] = fileRoot }).Build();
var fileService = new WorkRequestAttachmentService(new TestWebHostEnvironment(AppContext.BaseDirectory),
    fileConfig, NullLogger<WorkRequestAttachmentService>.Instance);
static IFormFile TestFile(string name, byte[] bytes)
{
    var stream = new MemoryStream(bytes);
    return new FormFile(stream, 0, bytes.Length, "Attachments", name) { Headers = new HeaderDictionary() };
}
var pdf = TestFile("receipt.pdf", "%PDF-1.4\n%%EOF"u8.ToArray());
var jpeg = TestFile("photo.jpg", [0xff, 0xd8, 0xff, 0xe0, 0, 0, 0, 0, 0, 0, 0, 0]);
var attachments = await fileService.SaveAsync([pdf, jpeg], "test-user");
var savedStream = fileService.OpenRead(attachments[0].StoragePath);
Check(attachments.Count == 2 && attachments[0].ContentType == "application/pdf" &&
    attachments[1].ContentType == "image/jpeg" &&
    savedStream is not null,
    "Lưu nhiều PDF và ảnh ngoài wwwroot với loại nội dung từ máy chủ.");
savedStream?.Dispose();
fileService.DeleteFiles(attachments);
var fakeRejected = false;
try { await fileService.SaveAsync([TestFile("fake.pdf", "not-a-pdf"u8.ToArray())], "test-user"); }
catch (ArgumentException) { fakeRejected = true; }
Check(fakeRejected, "Từ chối file giả mạo phần mở rộng PDF.");
var countRejected = false;
try { await fileService.SaveAsync(Enumerable.Range(0, 6).Select(_ => pdf).ToArray(), "test-user"); }
catch (ArgumentException) { countRejected = true; }
Check(countRejected, "Từ chối quá năm file minh chứng.");
var oversizedRejected = false;
try { await fileService.SaveAsync([TestFile("large.pdf", new byte[(int)WorkRequestAttachmentService.MaxFileSize + 1])], "test-user"); }
catch (ArgumentException) { oversizedRejected = true; }
Check(oversizedRejected, "Từ chối file vượt 5 MB.");
var monthlyMetrics = AttendanceMetrics.FromShifts(
    [nightResult with { LateMinutes = 30, LateDepartureMinutes = 45 },
     nightResult with { LateMinutes = 15, LateDepartureMinutes = 0 },
     nightResult with { WorkDate = new DateOnly(2026, 12, 2), LateMinutes = 0, LateDepartureMinutes = 30 },
     nightResult with { WorkDate = new DateOnly(2027, 1, 1), LateMinutes = 60, LateDepartureMinutes = 60 }],
    new DateOnly(2026, 12, 1), new DateOnly(2027, 1, 1));
Check(monthlyMetrics.LateDays == 1 && monthlyMetrics.LateArrivalMinutes == 45 &&
    monthlyMetrics.LateDepartureMinutes == 75,
    "Tổng hợp đi muộn theo ngày riêng biệt, cộng phút về muộn và chỉ lấy tháng đã chọn.");

var sessionManager = new DeviceSessionManager();
sessionManager.Online("FAKE1", 1, "S1");
var firstSession = sessionManager.TryGetOnline("FAKE1", out var first) ? first : null;
sessionManager.Online("FAKE1", 2, "S1");
Check(firstSession is { Generation: 1 } && sessionManager.TryGetOnline("FAKE1", out var reconnected) &&
    reconnected.UserId == 2 && reconnected.Generation == 2,
    "Phiên giả lập reconnect tăng generation và thay UserId.");
var fake = new FakeIsupSdk(new Dictionary<string, IReadOnlyList<string>>
{
    ["A"] = ["{\"AcsEvent\":{\"responseStatusStrg\":\"MORE\",\"totalMatches\":1,\"InfoList\":[{}]}}"],
    ["B"] = ["{\"AcsEvent\":{\"responseStatusStrg\":\"OK\",\"totalMatches\":0,\"InfoList\":[]}}"]
});
await Task.WhenAll(fake.SearchHistoryAsync("A", 0, CancellationToken.None), fake.SearchHistoryAsync("B", 0, CancellationToken.None));
Check(fake.Calls.Count == 2 && fake.Calls.Values.All(value => value == 1), "Fake SDK mô phỏng đồng bộ nhiều thiết bị độc lập.");
var benchmarkStart = System.Diagnostics.Stopwatch.StartNew();
var parsedCount = Enumerable.Range(0, 1000).Count(index => AttendanceAlarmParser.Parse(
    $"{{\"deviceID\":\"FAKE\",\"employeeNoString\":\"{index}\",\"time\":\"2026-12-01T08:30:00+07:00\"}}") is not null);
benchmarkStart.Stop();
Check(parsedCount == 1000 && benchmarkStart.Elapsed < TimeSpan.FromSeconds(5), "Benchmark parser 1.000 sự kiện giả lập.");
foreach (var size in new[] { 10_000, 50_000, 100_000 })
{
    var timer = System.Diagnostics.Stopwatch.StartNew();
    var count = Enumerable.Range(0, size).Count(index => AttendanceAlarmParser.Parse(
        $"{{\"deviceID\":\"FAKE\",\"employeeNoString\":\"{index}\",\"time\":\"2026-12-01T08:30:00+07:00\"}}") is not null);
    timer.Stop();
    Console.WriteLine($"BENCHMARK parser {size:N0}: {timer.ElapsedMilliseconds} ms, {count:N0} hợp lệ");
    Check(count == size, $"Benchmark parser {size:N0} sự kiện giả lập.");
}
var historyPage = AcsHistoryResponse.Parse("{\"AcsEvent\":{\"responseStatusStrg\":\"MORE\",\"totalMatches\":2,\"InfoList\":[{\"employeeNoString\":\"6\",\"time\":\"2026-12-01T08:30:00+07:00\"}]}}");
Check(historyPage is { More: true, TotalMatches: 2 } && historyPage.Entries.Count == 1,
    "Lịch sử ACS phân trang và đọc InfoList.");
Check(AcsHistoryResponse.Parse("{\"ResponseStatus\":{\"statusCode\":4}}") is null,
    "Phản hồi lỗi ISAPI không được xem là trang lịch sử rỗng.");
var xmlAlarm = AttendanceAlarmParser.Parse("<EventNotificationAlert><deviceID>MCC001</deviceID><dateTime>2026-12-01T08:30:00+07:00</dateTime><ACS><employeeNoString>6</employeeNoString><serialNo>100</serialNo></ACS></EventNotificationAlert>");
Check(xmlAlarm is { DeviceId: "MCC001", EmployeeCode: "6", SourceEventId: "100" } &&
    xmlAlarm.OccurredAt == new DateTimeOffset(2026, 12, 1, 1, 30, 0, TimeSpan.Zero),
    "ISUP Alarm ACS XML tách đúng mã nhân viên và thời gian UTC.");
var jsonAlarm = AttendanceAlarmParser.Parse("{\"deviceID\":\"MCC001\",\"dateTime\":\"2026-12-01T08:30:00+07:00\",\"AccessControllerEvent\":{\"employeeNoString\":\"6\"}}");
Check(jsonAlarm is { EmployeeCode: "6", DeviceId: "MCC001" }, "ISUP Alarm ISAPI JSON lồng nhau được đọc.");
Check(AttendanceAlarmParser.Parse("<x><employeeNoString>6</employeeNoString></x>") is null,
    "Alarm thiếu thời gian không tạo sự kiện chấm công.");
try { AttendanceAlarmParser.Parse("<!DOCTYPE x [<!ENTITY secret SYSTEM 'file:///etc/passwd'>]><x>&secret;</x>");
    throw new InvalidOperationException("XML DTD phải bị từ chối."); }
catch (System.Xml.XmlException) { Check(true, "XML DTD bị từ chối."); }
sessionManager.Online("MCC001", 12, "SERIAL1");
sessionManager.Online("MCC001", 13, "SERIAL1");
Check(sessionManager.Offline("MCC001", 12) is null &&
    sessionManager.TryGetOnline("MCC001", out var activeSession) && activeSession.UserId == 13,
    "Phiên ISUP cũ không thể đánh dấu offline phiên kết nối lại.");
Check(sessionManager.WithOnline("MCC001", session => session.UserId) == 13,
    "ISAPI luôn lấy UserID từ phiên ISUP hiện tại.");
Check(sessionManager.Offline("MCC001", 13)?.Online == false &&
    !sessionManager.TryGetOnline("MCC001", out _), "Phiên ISUP hiện tại chuyển offline đúng cách.");
sessionManager.Online("MCC002", 20, "SERIAL2");
Check(sessionManager.TryGetOnline("MCC002", out var second) && second.UserId == 20 &&
    !sessionManager.Touch("MCC002", 19) && sessionManager.Touch("MCC002", 20),
    "Quản lý nhiều thiết bị và chỉ cập nhật heartbeat của phiên hiện tại.");
try { NativeSdkLoader.LoadCms(Path.Combine(Path.GetTempPath(), "missing-isup-sdk"));
    throw new InvalidOperationException("SDK thiếu phải báo lỗi rõ ràng."); }
catch (FileNotFoundException) { Check(true, "Thiếu native SDK được báo lỗi rõ ràng."); }

var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer().Options;
await using var db = new ApplicationDbContext(options, new HttpContextAccessor());
var moduleAccess = EndpointRegistryV2.Find("Attendance", "Events", "GET");
Check(Type.GetType("NhatTanHRM.Controllers.AttendancePushController, NhatTanHRM") is null &&
    !typeof(AttendanceController).GetMethods().Any(method =>
        method.Name is "Provision" or "RotateToken" or "RevokeToken"),
    "HTTP Push và thao tác token đã được gỡ khỏi website.");
Check(moduleAccess is not null && EndpointRegistryV2.Template(moduleAccess)?.Family == "Attendance" &&
    typeof(AttendanceController).IsDefined(typeof(AutoValidateAntiforgeryTokenAttribute)),
    "Module chấm công dùng quyền động phía máy chủ và kiểm tra CSRF.");
foreach (var action in new[] { "Resolve", "Reprocess" })
    Check(typeof(AttendanceController).GetMethods().Any(method => method.Name == action &&
        method.IsDefined(typeof(HttpPostAttribute))), $"Thao tác {action} ghi dữ liệu qua POST.");

var indexes = db.Model.FindEntityType(typeof(AttendanceEvent))!.GetIndexes();
Check(db.Model.FindEntityType(typeof(AttendanceDevice))!.GetIndexes().Any(index =>
    index.IsUnique && index.Properties.Select(property => property.Name).SequenceEqual(["IsupDeviceId"])),
    "ISUP Device ID ánh xạ duy nhất vào danh mục máy chấm công hiện tại.");
Check(indexes.Any(index => index.IsUnique && index.Properties.Select(property => property.Name)
    .SequenceEqual(["DeviceId", "DeduplicationKey"])),
    "Khóa chống trùng tách theo từng thiết bị.");
var mapping = db.Model.FindEntityType(typeof(AttendanceEmployeeMapping))!;
Check(mapping.GetIndexes().Any(index => index.Properties.Select(property => property.Name)
    .SequenceEqual(["DeviceEmployeeCode", "EffectiveFrom"])) &&
    mapping.FindProperty("DeviceId") is null,
    "Ánh xạ ID nhân viên dùng chung cho mọi máy.");
Check(!db.Database.HasPendingModelChanges(), "Migration và snapshot khớp model runtime.");
Check(PermissionCatalogV2.Find("PersonalProfile.View")?.Category == PermissionCategoryV2.Personal &&
    PermissionCatalogV2.Find("PersonalWorkTasks.Progress")?.Category == PermissionCategoryV2.Personal &&
    PermissionCatalogV2.Find("WorkManagement.View")?.Category == PermissionCategoryV2.Management &&
    PermissionCatalogV2.Find("Leave.View")?.Category == PermissionCategoryV2.Management &&
    PermissionCatalogV2.Find("AttendanceExplanation.Approve")?.Category == PermissionCategoryV2.Management,
    "Quyền cá nhân được ẩn nhưng quyền quản lý dùng chung vẫn hiện trong ma trận.");
Check(AuthorizationAdministrationDisplayV2.Group("AttendanceExplanation", PermissionCategoryV2.Management) == "Đơn từ" &&
    AuthorizationAdministrationDisplayV2.Group("UnmappedFutureModule", PermissionCategoryV2.Management) == "Lịch và chấm công" &&
    AuthorizationAdministrationDisplayV2.Module("UnmappedFutureModule") == "UnmappedFutureModule",
    "Nhóm quyền có mục dự phòng cho module chưa ánh xạ.");
Check(EndpointRegistryV2.Template(EndpointRegistryV2.Find("EmployeeEducation", "Edit", "POST")!)?.Module == "Employees" &&
    EndpointRegistryV2.Template(EndpointRegistryV2.Find("ContractType", "Index", "GET")!)?.Module == "ContractTypes" &&
    AuthorizationAdministrationDisplayV2.Group("ContractTypes", PermissionCategoryV2.Management) == "Nhân sự" &&
    PermissionCatalogV2.Find("Education.Edit") is null && PermissionCatalogV2.Find("Dashboard.View") is null &&
    new[] { "ContractTypes.View", "Dashboard.Manage", "Employees.Edit", "Contracts.View", "Leave.Approve" }
        .All(code => PermissionCatalogV2.Find(code)?.Category == PermissionCategoryV2.Management),
    "Học vấn và loại hợp đồng nằm trong chức năng quản lý tương ứng.");
Check(EndpointRegistryV2.Template(EndpointRegistryV2.Find("PersonalAttendance", "Index", "GET")!) is { Family: "Personal", Module: "PersonalAttendance" } &&
    EndpointRegistryV2.Template(EndpointRegistryV2.Find("EmployeeContract", "MineDownload", "GET")!)?.Operation == "PersonalDownload" &&
    EndpointRegistryV2.Template(EndpointRegistryV2.Find("EmployeeContract", "Download", "GET")!)?.Operation == "Download" &&
    EndpointRegistryV2.Template(EndpointRegistryV2.Find("Home", "Management", "GET")!)?.Operation == "Manage",
    "Endpoint cá nhân được tách khỏi endpoint quản lý theo hành động thực tế.");
var attachmentMigration = db.Database.GetMigrations().Single(name => name.EndsWith("_AddSharedWorkRequestAttachments", StringComparison.Ordinal));
var attachmentSql = db.GetService<IMigrator>().GenerateScript("20261203111000_ExposeWorkManagementPermission", attachmentMigration);
Check(attachmentSql.Contains("INSERT INTO WorkRequestAttachments", StringComparison.OrdinalIgnoreCase) &&
    !attachmentSql.Contains("DROP TABLE [AttendanceExplanationAttachments]", StringComparison.OrdinalIgnoreCase),
    "Migration sao chép metadata file cũ và giữ bảng minh chứng cũ.");
var globalMappingMigration = db.Database.GetMigrations().Single(name =>
    name.EndsWith("_GlobalAttendanceEmployeeMapping", StringComparison.Ordinal));
var globalMappingSql = db.GetService<IMigrator>().GenerateScript("20261201006000_AddAttendanceIsupEncryptedKey", globalMappingMigration);
Check(globalMappingSql.Contains("CREATE TABLE [AttendanceEmployeeMappings]", StringComparison.OrdinalIgnoreCase) &&
    globalMappingSql.Contains("DROP TABLE [AttendanceDeviceMappings]", StringComparison.OrdinalIgnoreCase) &&
    globalMappingSql.Contains("Existing device mappings require an explicit merge", StringComparison.Ordinal),
    "Migration ánh xạ chung chặn xóa dữ liệu ánh xạ cũ.");
var keyMigration = db.Database.GetMigrations().Single(name =>
    name.EndsWith("_AddAttendanceIsupEncryptedKey", StringComparison.Ordinal));
var keySql = db.GetService<IMigrator>().GenerateScript("20261201005000_RemoveAttendanceHttpPushStorage", keyMigration);
Check(keySql.Contains("ADD [IsupKeyCiphertext]", StringComparison.OrdinalIgnoreCase) &&
    !keySql.Contains("DROP TABLE [AttendanceDevices]", StringComparison.OrdinalIgnoreCase),
    "Migration thêm cột key mã hóa mà giữ bản ghi thiết bị.");
var cleanupMigration = db.Database.GetMigrations().Single(name =>
    name.EndsWith("_RemoveAttendanceHttpPushStorage", StringComparison.Ordinal));
var cleanup = db.GetService<IMigrator>().GenerateScript("20261201004000_AddAttendanceIsupState", cleanupMigration);
Check(cleanup.Contains("DROP TABLE [AttendanceConnectionLogs]", StringComparison.OrdinalIgnoreCase) &&
    cleanup.Contains("DROP COLUMN [IntakeTokenHash]", StringComparison.OrdinalIgnoreCase) &&
    cleanup.Contains("DROP COLUMN [IntakeTokenCreatedAt]", StringComparison.OrdinalIgnoreCase) &&
    !cleanup.Contains("DROP TABLE [AttendanceEvents]", StringComparison.OrdinalIgnoreCase),
    "Migration chỉ xóa kho HTTP Push, giữ dữ liệu sự kiện chấm công.");
var tokenMigration = db.Database.GetMigrations().Single(name => name.EndsWith("_AddAttendanceDeviceUrlToken", StringComparison.Ordinal));
Check(db.GetService<IMigrator>().GenerateScript("20261201002000_ExpandAttendanceDeviceIntake", tokenMigration)
    .Contains("ALTER TABLE [AttendanceDevices] ADD [IntakeTokenHash]", StringComparison.OrdinalIgnoreCase),
    "Migration bổ sung hash token, không thay thế bảng thiết bị.");
var latest = db.Database.GetMigrations().Single(name => name.EndsWith("_ExpandAttendanceDeviceIntake", StringComparison.Ordinal));
var previous = db.Database.GetMigrations().Single(name => name.EndsWith("_AddAttendanceReceiptDiagnostics", StringComparison.Ordinal));
var upgrade = db.GetService<IMigrator>().GenerateScript(previous, latest);
Check(upgrade.Contains("CREATE TABLE [AttendanceConnectionLogs]", StringComparison.OrdinalIgnoreCase) &&
    upgrade.Contains("ALTER TABLE [AttendanceEvents] ADD [RawPayload]", StringComparison.OrdinalIgnoreCase) &&
    !upgrade.Contains("DROP TABLE [AttendanceEvents]", StringComparison.OrdinalIgnoreCase),
    "Migration thêm nhật ký và dữ liệu gốc, giữ bảng công cũ.");
var from = db.Database.GetMigrations().Single(name => name.EndsWith("_AddWorkScheduleSeries", StringComparison.Ordinal));
var to = db.Database.GetMigrations().Single(name => name.EndsWith("_AddAttendanceReceiptDiagnostics", StringComparison.Ordinal));
var sql = db.GetService<IMigrator>().GenerateScript(from, to, MigrationsSqlGenerationOptions.Idempotent);
string[] newTables = ["AttendanceDevices", "AttendanceDeviceMappings", "AttendanceEvents", "AttendanceEventResolutions"];
Check(newTables.All(table => sql.Contains($"CREATE TABLE [{table}]")) &&
    sql.Contains("ALTER TABLE [AttendanceEvents] ADD [ErrorReason]", StringComparison.OrdinalIgnoreCase) &&
    !sql.Contains("DROP TABLE", StringComparison.OrdinalIgnoreCase) &&
    !sql.Contains("ALTER TABLE [Employees]", StringComparison.OrdinalIgnoreCase) &&
    !sql.Contains("ALTER TABLE [WorkSchedules]", StringComparison.OrdinalIgnoreCase),
    "SQL nâng cấp chỉ thêm bảng chấm công và giữ dữ liệu cũ.");

static void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException(name);
    Console.WriteLine("PASS " + name);
}


    }
}

internal sealed class TestWebHostEnvironment(string root) : IWebHostEnvironment
{
    public string ApplicationName { get; set; } = "AttendanceTests";
    public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
    public string WebRootPath { get; set; } = Path.Combine(root, "wwwroot");
    public string EnvironmentName { get; set; } = "Test";
    public string ContentRootPath { get; set; } = root;
    public IFileProvider ContentRootFileProvider { get; set; } = new PhysicalFileProvider(root);
}

