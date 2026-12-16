using NhatTanHRM.Tests.Shared;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NhatTanHRM.Models;
using NhatTanHRM.Models.AuthorizationV2;
using NhatTanHRM.Services;

namespace NhatTanHRM.Tests.Approvals;

internal static class WorkflowHttpScenarios
{
    public static async Task RunAsync(BusinessFixture f, BusinessHost host, Action<string, bool> check)
    {
        async Task<HttpResponseMessage> Send(string user, string url, int status, HttpContent? body = null)
        {
            var response = await host.Send(user, url, body);
            if ((int)response.StatusCode != status) Console.WriteLine("ACTUAL_HTTP=" + response.StatusCode + " " + await response.Content.ReadAsStringAsync());
            check($"Workflow HTTP {user} {url.Split('?')[0]} => {status}", (int)response.StatusCode == status); return response;
        }
        async Task OpenDestination(NotificationTarget target, string user, int reference)
        {
            long id;
            await using (var db = f.Db()) { var n = new Notification { UserId = user, Target = target, ReferenceId = reference, Title = "Synthetic", Message = "Synthetic", EventKey = Guid.NewGuid().ToString("N"), SentAtUtc = DateTime.UtcNow }; db.Add(n); await db.SaveChangesAsync(); id = n.Id; }
            var redirect = await Send(user, "/Notifications/Open", 302, BusinessHost.Form(("id", id)));
            await Send(user, redirect.Headers.Location!.ToString(), 200);
            await Send("outsider", "/Notifications/Open", 404, BusinessHost.Form(("id", id)));
        }
        int profileId;
        await using (var db = f.Db())
        {
            var change = new EmployeeChangeRequest { EmployeeID = f.People["owner"], Details = [new() { FieldKey = "FirstName", OldValue = "\"owner\"", NewValue = "\"HTTP profile approved\"" }] };
            db.Add(change); await db.SaveChangesAsync(); profileId = change.RequestID;
        }
        await using (var scope = host.App.Services.CreateAsyncScope())
        {
            var workflow = scope.ServiceProvider.GetRequiredService<ApprovalWorkflowService>();
            var db = scope.ServiceProvider.GetRequiredService<NhatTanHRM.Data.ApplicationDbContext>();
            await workflow.CreateInstanceAsync(ApprovalRequestTypes.ProfileChange, f.People["owner"], f.BranchA, null, null, profileId, default); await db.SaveChangesAsync();
        }
        await OpenDestination(NotificationTarget.PersonalProfileRequest, "owner", profileId);
        await OpenDestination(NotificationTarget.ProfileReview, "manager", profileId);
        await Send("first", "/EmployeeChangeRequests/Approve", 302, BusinessHost.Form(("id", profileId)));
        await using (var db = f.Db()) check("Profile HTTP first step keeps original employee field", await db.Employees.AnyAsync(e => e.EmployeeID == f.People["owner"] && e.FirstName == "owner"));
        await Send("second", "/EmployeeChangeRequests/Approve", 302, BusinessHost.Form(("id", profileId)));
        await using (var db = f.Db()) check("Profile HTTP final step changes requested field once", await db.Employees.AnyAsync(e => e.EmployeeID == f.People["owner"] && e.FirstName == "HTTP profile approved") &&
            await db.EmployeeChangeRequests.AnyAsync(r => r.RequestID == profileId && r.Status == "Approved"));
        await Send("outsider", $"/MyProfile/RequestDetails/{profileId}", 404);

        var overtimeDate = DateOnly.FromDateTime(DateTime.Today).AddDays(40);
        await using (var db = f.Db())
        {
            db.WorkSchedules.Add(new() { EmployeeId = f.People["owner"], BranchId = f.BranchA, WorkDate = overtimeDate, Status = WorkScheduleStatus.Published, IsDayOff = true });
            await db.SaveChangesAsync();
        }
        await Send("owner", "/WorkRequests/Create", 302, BusinessHost.Form(("Kind", "Overtime"), ("BranchId", f.BranchA),
            ("From", overtimeDate.ToString("yyyy-MM-dd")), ("To", overtimeDate.ToString("yyyy-MM-dd")), ("StartTime", "08:00"), ("EndTime", "09:00"),
            ("Reason", "Synthetic overtime"), ("WorkContent", "Synthetic HTTP work")));
        int overtimeId;
        await using (var db = f.Db()) overtimeId = await db.WorkRequests.Where(r => r.Kind == WorkRequestKind.Overtime).Select(r => r.Id).SingleAsync();
        await Send("first", "/WorkRequests/Decide", 302, BusinessHost.Form(("id", overtimeId), ("actionName", "approve")));
        await using (var db = f.Db()) check("Overtime HTTP first step does not set official minutes", await db.WorkRequests.AnyAsync(r => r.Id == overtimeId && r.ApprovedMinutes == null && r.Status == WorkRequestStatus.Pending));
        await Send("second", "/WorkRequests/Decide", 302, BusinessHost.Form(("id", overtimeId), ("actionName", "approve")));
        await using (var db = f.Db()) check("Overtime HTTP final step records exactly sixty minutes", await db.WorkRequests.AnyAsync(r => r.Id == overtimeId && r.ApprovedMinutes == 60 && r.Status == WorkRequestStatus.Approved));

        var date = DateOnly.FromDateTime(DateTime.Today).AddDays(-2);
        var configuration = JsonSerializer.Serialize(new ShiftConfiguration("HTTP synthetic shift", null, "#334155", 1m, 0, 0, 15, 15, 15, 15,
            [new ShiftPeriod("08:00", "09:00", 0, 0, true, true, [])]), ShiftRules.Json);
        long scheduleId;
        await using (var db = f.Db())
        {
            var schedule = new WorkSchedule { EmployeeId = f.People["owner"], BranchId = f.BranchA, WorkDate = date, Status = WorkScheduleStatus.Published, Configuration = configuration, WorkMinutes = 60 };
            db.Add(schedule); await db.SaveChangesAsync(); scheduleId = schedule.Id;
        }
        var inTime = date.ToDateTime(new TimeOnly(8, 0)).ToString("yyyy-MM-ddTHH:mm:ss");
        var outTime = date.ToDateTime(new TimeOnly(9, 0)).ToString("yyyy-MM-ddTHH:mm:ss");
        await Send("owner", $"/AttendanceExplanation/Create?scheduleId={scheduleId}&periodIndex=0", 200);
        await Send("outsider", $"/AttendanceExplanation/Create?scheduleId={scheduleId}&periodIndex=0", 404);
        using (var body = new MultipartFormDataContent())
        {
            foreach (var pair in new Dictionary<string, string> { ["WorkScheduleId"] = scheduleId.ToString(), ["WorkDate"] = date.ToString("yyyy-MM-dd"), ["PeriodIndex"] = "0", ["Type"] = "MissingBoth", ["Reason"] = "Synthetic HTTP explanation", ["RequestedCheckIn"] = inTime, ["RequestedCheckOut"] = outTime }) body.Add(new StringContent(pair.Value), pair.Key);
            body.Add(new ByteArrayContent("%PDF-1.4 synthetic explanation"u8.ToArray()), "Attachments", "fixture.pdf");
            await Send("owner", "/AttendanceExplanation/Create", 302, body);
        }
        int explanationId; long attachment;
        await using (var db = f.Db())
        {
            explanationId = await db.WorkRequests.Where(r => r.Kind == WorkRequestKind.AttendanceExplanation).Select(r => r.Id).SingleAsync();
            attachment = await db.WorkRequestAttachments.Where(a => a.WorkRequestId == explanationId).Select(a => a.Id).SingleAsync();
        }
        await OpenDestination(NotificationTarget.AttendanceExplanation, "owner", explanationId);
        await Send("owner", $"/AttendanceExplanation/Attachment/{attachment}?download=true", 200);
        await Send("first", $"/AttendanceExplanation/Attachment/{attachment}?download=true", 200);
        await Send("outsider", $"/AttendanceExplanation/Attachment/{attachment}?download=true", 403);
        await Send("first", "/AttendanceExplanation/Decide", 302, BusinessHost.Form(("Id", explanationId), ("ActionName", "approve")));
        await using (var db = f.Db()) check("Explanation HTTP step one has no attendance adjustment", await db.WorkRequests.AnyAsync(r => r.Id == explanationId && r.Status == WorkRequestStatus.Pending) &&
            await db.Set<AttendanceExplanation>().AnyAsync(e => e.WorkRequestId == explanationId && e.ApprovedCheckIn == null));
        await Send("second", "/AttendanceExplanation/Decide", 302, BusinessHost.Form(("Id", explanationId), ("ActionName", "approve")));
        await using (var db = f.Db()) check("Explanation HTTP final step applies approved check-in/out", await db.WorkRequests.AnyAsync(r => r.Id == explanationId && r.Status == WorkRequestStatus.Approved) &&
            await db.Set<AttendanceExplanation>().AnyAsync(e => e.WorkRequestId == explanationId && e.ApprovedCheckIn != null && e.ApprovedCheckOut != null));
        await Send("manager", "/AttendanceExplanation/Export", 200);
        await Send("outsider", "/AttendanceExplanation/Export", 403);
        // A paired revocation is performed only on the isolated fixture, then restored before backup rehearsal.
        await using (var db = f.Db())
        {

            var target = await db.AuthV2Permissions.SingleAsync(p => p.Code == "Leave.Reject");

            db.AuthV2UserOverrides.Add(new() { UserId = "second", PermissionId = target.Id, Effect = OverrideEffectV2.Deny, ActorUserId = "super", UpdatedAt = DateTimeOffset.UtcNow, Reason = "Synthetic HTTP revocation" });
            await db.SaveChangesAsync();
        }
        await Send("second", "/WorkRequests/Decide", 403, BusinessHost.Form(("id", 1), ("actionName", "reject"), ("note", "revoked")));
        await using (var db = f.Db())
        {

            var newId = await db.AuthV2Permissions.Where(p => p.Code == "Leave.Reject").Select(p => p.Id).SingleAsync();

            db.AuthV2UserOverrides.Remove(await db.AuthV2UserOverrides.SingleAsync(p => p.UserId == "second" && p.PermissionId == newId));
            await db.SaveChangesAsync();
        }
    }
}
