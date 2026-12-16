using NhatTanHRM.Tests.Shared;
using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Models.AuthorizationV2;
using NhatTanHRM.Services;
using NhatTanHRM.Services.AuthorizationV2;

namespace NhatTanHRM.Tests.Approvals;

internal static class WorkflowLifecycleAcceptance
{
    public static async Task RunAsync(BusinessFixture f, BusinessHost host, Action<string, bool> check)
    {
        async Task Send(string user, string route, HttpContent? form = null, int expected = 302)
        {
            using var response = await host.Send(user, route, form);
            check($"Lifecycle HTTP {user} {route.Split('?')[0]} => {expected}", (int)response.StatusCode == expected);
        }
        var counter = 0;
        async Task<int> Create(string type)
        {
            var date = DateOnly.FromDateTime(DateTime.Today).AddDays(type == "OVERTIME" ? 100 + counter++ : -100 - counter++);
            long scheduleId;
            await using (var db = f.Db())
            {
                var configuration = JsonSerializer.Serialize(new ShiftConfiguration("Workflow one level", null, "#334155", 1m, 0, 0, 15, 15, 15, 15,
                    [new ShiftPeriod("08:00", "09:00", 0, 0, true, true, [])]), ShiftRules.Json);
                var schedule = new WorkSchedule { EmployeeId = f.People["owner"], BranchId = f.BranchA, WorkDate = date, Status = WorkScheduleStatus.Published,
                    IsDayOff = type == "OVERTIME", WorkMinutes = type == "OVERTIME" ? 0 : 60, Configuration = type == "OVERTIME" ? null : configuration };
                db.Add(schedule); await db.SaveChangesAsync(); scheduleId = schedule.Id;
            }
            if (type == "OVERTIME")
                await Send("owner", "/WorkRequests/Create", BusinessHost.Form(("Kind", "Overtime"), ("BranchId", f.BranchA),
                    ("From", date.ToString("yyyy-MM-dd")), ("To", date.ToString("yyyy-MM-dd")), ("StartTime", "08:00"), ("EndTime", "09:00"), ("Reason", "Workflow lifecycle"), ("WorkContent", "One level")));
            else
                await Send("owner", "/AttendanceExplanation/Create", BusinessHost.Form(("WorkScheduleId", scheduleId), ("WorkDate", date.ToString("yyyy-MM-dd")),
                    ("PeriodIndex", 0), ("Type", "MissingBoth"), ("Reason", "Workflow lifecycle"),
                    ("RequestedCheckIn", date.ToDateTime(new TimeOnly(8, 0)).ToString("yyyy-MM-ddTHH:mm:ss")), ("RequestedCheckOut", date.ToDateTime(new TimeOnly(9, 0)).ToString("yyyy-MM-ddTHH:mm:ss"))));
            await using var lookup = f.Db();
            return await lookup.WorkRequests.Where(r => r.EmployeeId == f.People["owner"] && r.StartsAt.Date == date.ToDateTime(TimeOnly.MinValue)).Select(r => r.Id).SingleAsync();
        }
        foreach (var type in new[] { "OVERTIME", "ATTENDANCE_EXPLANATION" })
        {
            await Send("manager", "/Branch/SaveWorkflow", BusinessHost.Form(("id", f.BranchA), ("requestType", type), ("employeeId", f.People["owner"]), ("level1", f.People["first"]), ("level1", f.People["manager"])));
            var id = await Create(type);
            var route = type == "OVERTIME" ? "/WorkRequests/Decide" : "/AttendanceExplanation/Decide";
            await Send("first", route, BusinessHost.Form(("id", id), ("actionName", "approve"), ("note", "Một cấp")));
            await using (var db = f.Db())
            {
                check("One-level final business state " + type, await db.WorkRequests.AnyAsync(r => r.Id == id && r.Status == WorkRequestStatus.Approved));
                check("One-level final side effects " + type, type == "OVERTIME"
                    ? await db.WorkRequests.AnyAsync(r => r.Id == id && r.ApprovedMinutes == 60)
                    : await db.Set<AttendanceExplanation>().AnyAsync(e => e.WorkRequestId == id && e.ApprovedCheckIn != null && e.ApprovedCheckOut != null));
            }
            var reject = await Create(type);
            await Send("first", route, BusinessHost.Form(("id", reject), ("actionName", "reject"), ("note", "Từ chối kiểm thử")));
            await using (var db = f.Db()) check("Rejected business state has no final side effects " + type,
                await db.WorkRequests.AnyAsync(r => r.Id == reject && r.Status == WorkRequestStatus.Rejected && r.ApprovedMinutes == null) &&
                !await db.Set<AttendanceExplanation>().AnyAsync(e => e.WorkRequestId == reject && e.ApprovedCheckIn != null));
            var cancel = await Create(type);
            await Send("owner", route, BusinessHost.Form(("id", cancel), ("actionName", "cancel"), ("note", "Hủy kiểm thử")));
            await using (var db = f.Db()) check("Owner cancellation terminates snapshot " + type, await db.ApprovalInstances.AnyAsync(i => i.WorkRequestId == cancel && i.Status == ApprovalInstanceStatus.Cancelled));
        }
        // Revoking just Download keeps Approve but must prevent new assignments without evidence access.
        await using (var db = f.Db())
        {
            var config = new AuthorizationConfigurationV2(db, new(new EfAuthorizationStoreV2(db)));
            await config.SetOverridesAsync("super", "manager", new Dictionary<string, OverrideEffectV2> { ["Leave.Download"] = OverrideEffectV2.Deny }, "Fixture evidence revocation");
        }
        await Send("super", "/Branch/SaveWorkflow", BusinessHost.Form(("id", f.BranchA), ("requestType", "LEAVE"), ("level1", f.People["manager"])));
        await using (var db = f.Db())
        {
            check("Ineligible evidence reviewer cannot replace branch configuration", !await db.ApprovalWorkflows.AnyAsync(w => w.EmployeeId == null && w.DepartmentId == null && w.BranchId == f.BranchA && w.RequestTypeCode == "LEAVE" && w.Steps.Any(s => s.StepOrder == 1 && s.Approvers.Any(a => a.EmployeeId == f.People["manager"]))));
            var config = new AuthorizationConfigurationV2(db, new(new EfAuthorizationStoreV2(db)));
            await config.SetOverridesAsync("super", "manager", new Dictionary<string, OverrideEffectV2>(), "Restore fixture permissions");
        }
    }
}
