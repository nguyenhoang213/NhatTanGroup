using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Controllers;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.AuthorizationV2;
using NhatTanHRM.Services;
using NhatTanHRM.Services.AuthorizationV2;
using NhatTanHRM.Services.AuthorizationV2.Endpoints;

namespace NhatTanHRM.Tests.AuthorizationV2;

internal static class AttendancePunchEditorChecks
{
    public static async Task RunAsync(Action<string, bool> check)
    {
        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase("punch-edit-" + Guid.NewGuid()).Options, new HttpContextAccessor());
        using var metadata = db.SuspendAuthorizationScopeV2();
        db.Employees.Add(new Employee { EmployeeID = 42, EmployeeCode = "RAM42", FirstName = "RAM", BranchID = 7 });
        var before = new DateTimeOffset(2026, 12, 20, 8, 7, 31, TimeSpan.FromHours(7));
        var punch = new AttendanceEvent { Id = 201, EmployeeId = 42, BranchId = 7, DeviceId = 9,
            Kind = AttendanceEventKind.Punch, Status = AttendanceEventStatus.Recorded, OccurredAt = before,
            ReceivedAt = before.AddSeconds(4), RawPayload = "original payload", PayloadHash = "original hash",
            DeduplicationKey = "original key", SourceEventId = "source-201" };
        db.AttendanceEvents.AddRange(punch, new AttendanceEvent { Id = 202, EmployeeId = 42, BranchId = 7, DeviceId = 10,
            Kind = AttendanceEventKind.Punch, Status = AttendanceEventStatus.Mapped, OccurredAt = before });
        await db.SaveChangesAsync();
        var auditCount = await db.AuditLogs.CountAsync();
        var store = new Store();
        var editor = new AttendancePunchEditor(db, new AuthorizationEngineV2(store));
        async Task<bool> Reject<T>(Func<Task> action) where T : Exception
        { try { await action(); return false; } catch (T) { return true; } }
        var form = await editor.FormAsync("admin", 201, 42, default);
        check("Punch edit reads the selected employee's received instant in Vietnam time", form.LocalTime == before.DateTime && form.OriginalTime == before);
        form.LocalTime = new DateTime(2026, 12, 20, 8, 0, 0);
        store.Admin = false;
        check("Ordinary business roles cannot edit a received punch", await Reject<UnauthorizedAccessException>(() => editor.SaveAsync("manager", form, default)) && punch.OccurredAt == before);
        store.Admin = true; store.Active = false;
        check("Inactive administrator cannot edit attendance", await Reject<UnauthorizedAccessException>(() => editor.SaveAsync("admin", form, default)));
        store.Active = true;
        check("A different employee cannot be substituted in a punch request", await Reject<RequestRuleException>(() => editor.FormAsync("admin", 201, 43, default)));
        form.OriginalTime = before.AddSeconds(1);
        check("An outdated source timestamp prevents a lost update", await Reject<DbUpdateConcurrencyException>(() => editor.SaveAsync("admin", form, default)) && punch.OccurredAt == before);
        form.OriginalTime = before;
        form.LocalTime = new DateTime(1, 1, 1);
        check("Invalid timestamp is rejected before changing the source", await Reject<RequestRuleException>(() => editor.SaveAsync("admin", form, default)) && punch.OccurredAt == before);
        form.LocalTime = new DateTime(2026, 12, 20, 8, 0, 0);
        var period = new AttendanceClosingPeriod { Id = 1, BranchId = 7, Month = new(2026, 12, 1), Status = AttendanceClosingStatus.Closed };
        db.AttendanceClosingPeriods.Add(period); await db.SaveChangesAsync();
        check("Closed attendance periods cannot be changed through raw time editing", await Reject<RequestRuleException>(() => editor.SaveAsync("admin", form, default)) && punch.OccurredAt == before);
        period.Status = AttendanceClosingStatus.PendingLevel1; await db.SaveChangesAsync();
        check("Pending approval periods block raw time changes", await Reject<RequestRuleException>(() => editor.SaveAsync("admin", form, default)));
        period.Status = AttendanceClosingStatus.Draft; period.Level1EditingLocked = true; await db.SaveChangesAsync();
        check("Locked editing also blocks the administrator time editor", await Reject<RequestRuleException>(() => editor.SaveAsync("admin", form, default)));
        period.Level1EditingLocked = false; await db.SaveChangesAsync();
        await editor.SaveAsync("admin", form, default);
        check("Administrator changes only the chosen received punch time", punch.OccurredAt == new DateTimeOffset(2026, 12, 20, 1, 0, 0, TimeSpan.Zero) && (await db.AttendanceEvents.FindAsync(202L))!.OccurredAt == before);
        check("Editing preserves received metadata, payload and deduplication identity", punch.ReceivedAt == before.AddSeconds(4) && punch.RawPayload == "original payload" && punch.PayloadHash == "original hash" && punch.DeduplicationKey == "original key" && punch.SourceEventId == "source-201" && punch.Status == AttendanceEventStatus.Recorded);
        check("Time editor creates no new event, explanation, resolution or audit", await db.AttendanceEvents.CountAsync() == 2 && !await db.WorkRequests.AnyAsync() && !await db.AttendanceEventResolutions.AnyAsync() && await db.AuditLogs.CountAsync() == auditCount);
        check("Reusing the saved form cannot silently overwrite its newer timestamp", await Reject<DbUpdateConcurrencyException>(() => editor.SaveAsync("admin", form, default)));
        foreach (var verb in new[] { "GET", "POST" })
            check("Punch editor " + verb + " is an explicit singleton administrator endpoint", EndpointRegistryV2.Template(EndpointRegistryV2.Find("ManagedAttendance", "EditPunch", verb)!).Family == "System");
        check("Punch time changes require POST anti-forgery", typeof(ManagedAttendanceController).GetMethods().Single(m => m.Name == "EditPunch" && m.IsDefined(typeof(HttpPostAttribute), false)).IsDefined(typeof(ValidateAntiForgeryTokenAttribute), false));
    }
    private sealed class Store : IAuthorizationStoreV2
    {
        public bool Admin = true, Active = true;
        public Task<AuthorizationStateV2?> LoadAsync(string userId, CancellationToken ct = default) => Task.FromResult<AuthorizationStateV2?>(new(
            new(userId, Active, null, 1, true, Admin, null, false, null, null), null,
            new Dictionary<string, PermissionStateV2>(), new HashSet<string>(), new HashSet<string>(), new Dictionary<string, OverrideEffectV2>(), 1));
    }
}
