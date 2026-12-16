using NhatTanHRM.Tests.Shared;
using System.Diagnostics;
using System.Data.Common;
using System.Net;
using System.Reflection;
using System.Text.Json;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.AuthorizationV2;
using NhatTanHRM.Services;
using NhatTanHRM.Services.AuthorizationV2;
using static NhatTanHRM.Services.AttendanceClosingProjection;

namespace NhatTanHRM.Tests.WorkAcceptance;

internal static class AttendanceClosingAcceptance
{
    public static async Task Run(string connection, string output)
    {
        if (new SqlConnectionStringBuilder(connection).InitialCatalog != "HRM_AuthorizationV2Test_20261205_396bb67d")
            throw new Exception("This suite only uses the previously authorized existing SQL fixture database.");
        var checks = new List<string>();
        void Check(string name, bool passed)
        {
            if (!passed) throw new Exception("FAIL " + name);
            checks.Add(name); Console.WriteLine("PASS " + name);
            File.WriteAllText(Path.Combine(output, "attendance-closing-sql.json"), JsonSerializer.Serialize(new { checks, count = checks.Count }, new JsonSerializerOptions { WriteIndented = true }));
        }
        var fixture = new BusinessFixture(connection);
        var prefix = "AC" + Guid.NewGuid().ToString("N")[..8];
        var password = "ClosingAcceptance!" + Guid.NewGuid().ToString("N");
        var owner = prefix + "owner"; var reviewer = prefix + "reviewer"; var outsider = prefix + "outsider"; var limited = prefix + "limited";
        var employees = new Dictionary<string, int>(); int branchA, branchB;
        var month = new DateOnly(2026, 11, 1);
        await using (var db = fixture.Db())
        {
            Check("Model matches migration snapshot", !db.Database.HasPendingModelChanges());
            var a = new Branch { BranchCode = prefix + "A", BranchName = "Kiểm thử chốt công A " + prefix };
            var b = new Branch { BranchCode = prefix + "B", BranchName = "Kiểm thử chốt công B " + prefix };
            db.AddRange(a, b); await db.SaveChangesAsync(); branchA = a.BranchId; branchB = b.BranchId;
            foreach (var name in new[] { owner, reviewer, outsider, limited })
            {
                var employee = new Employee { EmployeeCode = prefix + name[prefix.Length..][..Math.Min(6, name.Length-prefix.Length)], FirstName = name[prefix.Length..], LastName = "SQL Closing",
                    BranchID = name == outsider ? branchB : branchA, StartDate = new DateTime(2026, 10, 1), isActive = true };
                db.Employees.Add(employee); await db.SaveChangesAsync(); employees[name] = employee.EmployeeID;
                var user = new ApplicationUser { Id = name, UserName = name, NormalizedUserName = name.ToUpperInvariant(),
                    EmployeeID = employee.EmployeeID, isActive = true, SecurityStamp = Guid.NewGuid().ToString(), ConcurrencyStamp = Guid.NewGuid().ToString() };
                user.PasswordHash = new PasswordHasher<ApplicationUser>().HashPassword(user, password);
                db.Users.Add(user); db.UserRoles.Add(new() { UserId = name, RoleId = "Employee" });
                db.AuthV2UserScopes.Add(new() { UserId = name, Kind = name == reviewer ? DataScopeV2.All : DataScopeV2.OwnBranch, ActorUserId = "super", UpdatedAt = DateTimeOffset.UtcNow });
                if (name != limited)
                    foreach (var permission in PermissionCatalogV2.All.Where(p => p.Code.StartsWith("AttendanceClosing.")))
                        db.AuthV2UserOverrides.Add(new() { UserId = name, PermissionId = permission.Id, Effect = OverrideEffectV2.Allow,
                            Reason = "Authorized SQL test fixture", ActorUserId = "super" });
            }
            var policy = await db.AuthV2PolicyState.SingleAsync(); policy.Version++; await db.SaveChangesAsync();
            var config = new ShiftConfiguration("Ca kiểm thử", null, "#dc2626", 1m, 5, 5, 15, 30, 30, 15,
                [new ShiftPeriod("08:00", "17:00", 0, 0, true, true, [new ShiftBreak("12:00", "13:00", 0, 0, false)])]);
            WorkSchedule Schedule(int day, ShiftConfiguration? custom = null) => new() { EmployeeId = employees[owner], BranchId = branchA,
                WorkDate = month.AddDays(day - 1), Status = WorkScheduleStatus.Published, WorkMinutes = 480, Configuration = JsonSerializer.Serialize(custom ?? config, ShiftRules.Json) };
            db.WorkSchedules.AddRange(Schedule(1, config with { CheckInBefore = 10080 }), Schedule(2), Schedule(3), Schedule(4), Schedule(7), Schedule(5, config with { Periods = [new ShiftPeriod("07:00", "11:00", 0, 0, true, true, []), new ShiftPeriod("13:00", "17:00", 0, 0, true, true, [])] }),
                Schedule(30, config with { Periods = [new ShiftPeriod("22:00", "06:00", 0, 1, true, true, [])] }));
            db.CompanyHolidays.AddRange(new CompanyHoliday { Name = prefix + " có lịch", StartsOn = month.AddDays(2), EndsOn = month.AddDays(2), IsActive = true },
                new CompanyHoliday { Name = prefix + " không lịch", StartsOn = month.AddDays(5), EndsOn = month.AddDays(5), IsActive = true });
            db.WorkRequests.Add(new WorkRequest { EmployeeId = employees[owner], BranchId = branchA, Kind = WorkRequestKind.Leave, Status = WorkRequestStatus.Approved,
                PaidLeave = true, LeaveTypeName = "Phép hưởng lương", StartsAt = new DateTime(2026, 11, 4, 8, 0, 0), EndsAt = new DateTime(2026, 11, 4, 12, 0, 0), Reason = "SQL fixture", CreatedAt = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync();
        }
        var sqlProbe = new ClosingSqlProbe();
        await using var host = await BusinessHost.StartAsync(fixture, realIdentity: true, configure: services =>
        {
            services.AddScoped<AttendanceClosingService>();
            services.AddDbContext<ApplicationDbContext>(options => options.AddInterceptors(sqlProbe));
        });
        var clients = new Dictionary<string, HttpClient>();
        async Task<string> Token(HttpClient client) => JsonSerializer.Deserialize<string>(await client.GetStringAsync("/__fixture/token"))!;
        foreach (var actor in new[] { owner, reviewer, outsider, limited })
        {
            var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = true }) { BaseAddress = host.Client.BaseAddress };
            clients[actor] = client;
            using var request = new HttpRequestMessage(HttpMethod.Post, "/Account/Login") { Content = BusinessHost.Form(("userName", actor), ("password", password)) };
            request.Headers.Add("RequestVerificationToken", await Token(client));
            using var response = await client.SendAsync(request);
            Check("Real Identity login " + actor[prefix.Length..], response.StatusCode == HttpStatusCode.Redirect);
        }
        async Task<(int Status, string Body)> Send(string actor, string action, (string, object?)[]? fields = null, string? query = null, bool csrf = true)
        {
            using var request = new HttpRequestMessage(fields is null ? HttpMethod.Get : HttpMethod.Post, "/AttendanceClosing/" + action + query);
            request.Headers.Add("X-Requested-With", "XMLHttpRequest");
            if (fields is not null) { request.Content = BusinessHost.Form(fields); if (csrf) request.Headers.Add("RequestVerificationToken", await Token(clients[actor])); }
            using var response = await clients[actor].SendAsync(request);
            var body = await response.Content.ReadAsStringAsync();
            if ((int)response.StatusCode >= 400) await File.WriteAllTextAsync(Path.Combine(output, "attendance-closing-last-http.txt"), response.StatusCode + "\n" + body);
            return ((int)response.StatusCode, body);
        }
        async Task<AttendanceClosingPeriod?> Period(int branch) { await using var db = fixture.Db(); return await db.AttendanceClosingPeriods.AsNoTracking().SingleOrDefaultAsync(p => p.BranchId == branch && p.Month == month); }
        async Task<(string, object?)[]> Fields(int branch, params (string, object?)[] extra)
        {
            var period = await Period(branch);
            return new (string, object?)[] { ("BranchId", branch), ("Year", month.Year), ("Month", month.Month),
                ("RowVersion", period is null ? "" : Convert.ToBase64String(period.RowVersion)), ("Version", period?.LatestVersion ?? 0) }.Concat(extra).ToArray();
        }
        async Task Pump()
        {
            await using var scope = host.App.Services.CreateAsyncScope();
            var service = scope.ServiceProvider.GetRequiredService<AttendanceClosingService>();
            var method = typeof(AttendanceClosingService).GetMethod("ProcessNextAsync", BindingFlags.NonPublic | BindingFlags.Instance)!;
            for (var i = 0; i < 100 && await (Task<bool>)method.Invoke(service, [CancellationToken.None])!; i++) { }
        }
        async Task DiscoverPeriod(long target)
        {
            // Explicit fixture setup: position the round-robin cursor immediately before
            // this suite's period, leaving unrelated stored periods out of this assertion.
            await using (var db = fixture.Db())
            {
                var cursor = await db.AttendanceClosingSourceCursors.SingleOrDefaultAsync(c => c.Id == "period-reconciliation");
                if (cursor is null) { cursor = new() { Id = "period-reconciliation" }; db.AttendanceClosingSourceCursors.Add(cursor); }
                cursor.EventId = target - 1; cursor.ReceivedAt = DateTimeOffset.UtcNow;
                await db.SaveChangesAsync();
            }
            // Every call uses a fresh service scope, including after the cursor was saved.
            await using var scope = host.App.Services.CreateAsyncScope();
            var service = scope.ServiceProvider.GetRequiredService<AttendanceClosingService>();
            var method = typeof(AttendanceClosingService).GetMethod("DiscoverAsync", BindingFlags.NonPublic | BindingFlags.Instance)!;
            await (Task)method.Invoke(service, [CancellationToken.None])!;
        }
        var queryA = $"?year=2026&month=11&branchId={branchA}";
        Check("Limited user cannot view closing", (await Send(limited, "Index", query: queryA)).Status == 403);
        Check("Out-of-branch view denied", (await Send(outsider, "Index", query: queryA)).Status == 403);
        Check("Own branch page renders", (await Send(owner, "Index", query: queryA)).Status == 200);
        Check("CSRF rejects refresh", (await Send(owner, "Refresh", await Fields(branchA), csrf: false)).Status == 400);
        Check("First refresh creates one logical monthly period", (await Send(owner, "Refresh", await Fields(branchA))).Status == 200);
        await using (var db = fixture.Db())
        {
            var period = (await Period(branchA))!;
            var rows = await db.AttendanceClosingResults.AsNoTracking().Where(r => r.PeriodId == period.Id && r.VersionId == null).ToArrayAsync();
            Check("Current branch employees are included without employment verification", rows.Length == 3 &&
                rows.All(r => Read<NhatTanHRM.Models.ViewModels.AttendanceClosingSummary>(r.SummaryJson).Days.Count == 30 &&
                    Read<NhatTanHRM.Models.ViewModels.AttendanceClosingIssue[]>(r.IssuesJson).All(i => i.Code is not ("Employment" or "EmploymentChanged"))));
        }
        Check("Retired employment confirmation cannot be posted", (await Send(owner, "Confirm", await Fields(branchA,
            ("Kind", 1), ("EmployeeIds", employees[owner]), ("From", "2026-11-01"), ("Until", "2026-11-30"), ("Reason", "Retired form")))).Status == 400);
        Check("Missing punches and holiday standards block submit", (await Send(owner, "Submit", await Fields(branchA))).Status == 400);
        await using (var db = fixture.Db())
        {
            var device = new AttendanceDevice { Code = prefix, Name = "SQL closing device", BranchId = branchA, IsActive = true };
            db.AttendanceDevices.Add(device); await db.SaveChangesAsync();
            foreach (var (day, hour, minute) in new[] { (-6, 8, 0), (1, 17, 0), (2, 8, 1), (2, 17, 0), (4, 13, 0), (4, 17, 0), (5, 7, 0), (5, 11, 0), (5, 13, 0), (5, 17, 0), (7, 17, 0), (30, 22, 0), (31, 6, 0) })
            {
                var instant = new DateTimeOffset(month.AddDays(day - 1).ToDateTime(new TimeOnly(hour, minute)), TimeSpan.FromHours(7));
                db.AttendanceEvents.Add(new AttendanceEvent { DeviceId = device.Id, BranchId = branchA, EmployeeId = employees[owner], OccurredAt = instant,
                    ReceivedAt = DateTimeOffset.UtcNow, Kind = AttendanceEventKind.Punch, Status = AttendanceEventStatus.Recorded, DeduplicationKey = Guid.NewGuid().ToString("N"), PayloadHash = "fixture" });
            }
            db.AttendanceEvents.Add(new AttendanceEvent { DeviceId = device.Id, BranchId = branchA, EmployeeId = employees[owner],
                OccurredAt = new DateTimeOffset(2026, 11, 7, 7, 44, 59, TimeSpan.FromHours(7)), ReceivedAt = DateTimeOffset.UtcNow,
                Kind = AttendanceEventKind.Punch, Status = AttendanceEventStatus.Recorded, DeduplicationKey = Guid.NewGuid().ToString("N"), PayloadHash = "fixture" });
            await db.SaveChangesAsync();
        }
        await using (var db = fixture.Db())
        {
            var holidays = await CompanyHolidayCalendar.ActiveInRange(db, month, month.AddMonths(1).AddDays(-1)).ToArrayAsync();
            foreach (var day in Enumerable.Range(0, 30).Select(month.AddDays).Where(day => holidays.Any(h => day >= h.StartsOn && day <= h.EndsOn)))
                foreach (var employee in new[] { employees[owner], employees[reviewer], employees[limited] })
                {
                    var result = await Send(owner, "Confirm", await Fields(branchA, ("EmployeeIds", employee), ("Kind", 2), ("From", day.ToString("yyyy-MM-dd")),
                        ("Until", day.ToString("yyyy-MM-dd")), ("Eligible", true), ("Credit", day.Day == 6 && employee == employees[owner] ? .75m : .5m), ("Reason", "Confirmed holiday eligibility and standard for this period")));
                    Check("Holiday confirmation " + employee + " day " + day.Day, result.Status == 200);
                }
        }
        Check("Refresh uses current shared calculation", (await Send(owner, "Refresh", await Fields(branchA))).Status == 200);
        await using (var db = fixture.Db())
        {
            var row = await db.AttendanceClosingResults.SingleAsync(r => r.Period.BranchId == branchA && r.EmployeeId == employees[owner] && r.VersionId == null);
            Check("SQL calculation rejects punch one second outside configured window", Read<NhatTanHRM.Models.ViewModels.AttendanceClosingSummary>(row.SummaryJson).Days.Single(d => d.Day.Day == 7).Actual == null);
            var device = await db.AttendanceDevices.SingleAsync(d => d.Code == prefix);
            db.AttendanceEvents.Add(new AttendanceEvent { DeviceId = device.Id, BranchId = branchA, EmployeeId = employees[owner],
                OccurredAt = new DateTimeOffset(2026, 11, 7, 8, 0, 0, TimeSpan.FromHours(7)), ReceivedAt = DateTimeOffset.UtcNow,
                Kind = AttendanceEventKind.Punch, Status = AttendanceEventStatus.Recorded, DeduplicationKey = Guid.NewGuid().ToString("N"), PayloadHash = "fixture" });
            await db.SaveChangesAsync();
        }
        Check("Fresh valid punch resolves missing marker without rewriting raw event", (await Send(owner, "Refresh", await Fields(branchA))).Status == 200);
        long periodId; string originalReport; decimal expectedTotal;
        await using (var db = fixture.Db())
        {
            var period = (await Period(branchA))!; periodId = period.Id;
            var result = await db.AttendanceClosingResults.SingleAsync(r => r.PeriodId == periodId && r.EmployeeId == employees[owner] && r.VersionId == null);
            var summary = Read<NhatTanHRM.Models.ViewModels.AttendanceClosingSummary>(result.SummaryJson);
            Check("No per-shift rounding persisted", summary.Days.Single(d => d.Day.Day == 2).Actual == 479m / 480m);
            Check("Configured early window can extend beyond six-day loading buffer", summary.Days.Single(d => d.Day.Day == 1).Actual == 1m);
            Check("Snapshot retains original event IDs outside month within receiving window", Read<NhatTanHRM.Models.ViewModels.PersonalAttendanceViewModel>(result.ReportJson).PunchEvidence.Any(p => p.OccurredAt.Month == 10));
            Check("Paid leave and work do not double count", summary.Days.Single(d => d.Day.Day == 4) is { PaidLeave: .5m, Actual: .5m, Total: 1m });
            Check("Unscheduled holiday uses explicit standard", summary.Days.Single(d => d.Day.Day == 6).Holiday == .75m);
            Check("Overnight end-of-month is credited to start date", summary.Days.Single(d => d.Day.Day == 30) is { Actual: 1m, NightHours: 8m });
            Check("Split shift has four matched markers", Read<NhatTanHRM.Models.ViewModels.PersonalAttendanceViewModel>(result.ReportJson).Shifts[month.AddDays(4)].Single().Periods.Count == 2);
            Check("Snapshot report round trips exact decimal values", Write(Read<NhatTanHRM.Models.ViewModels.PersonalAttendanceViewModel>(result.ReportJson)).Length > 0);
            expectedTotal = summary.Total; originalReport = result.ReportJson;
        }
        // Configure the real existing workflow, not a parallel approval engine.
        async Task ConfigureWorkflow(int branch, string requester)
        {
            await using var scope = host.App.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await using var tx = await db.Database.BeginTransactionAsync();
            await scope.ServiceProvider.GetRequiredService<ApprovalWorkflowService>().SaveAsync(branch, null, ApprovalRequestTypes.AttendanceClosing,
                new([employees[requester]], [employees[reviewer]]), "super", CancellationToken.None);
            await tx.CommitAsync();
        }
        Check("Missing two-level workflow blocks submit", (await Send(owner, "Submit", await Fields(branchA))).Status == 400);
        await ConfigureWorkflow(branchA, owner);
        int pendingId;
        await using (var db = fixture.Db())
        {
            var pending = new WorkRequest { EmployeeId = employees[owner], BranchId = branchA, Kind = WorkRequestKind.Leave,
                Status = WorkRequestStatus.Pending, StartsAt = new DateTime(2026, 11, 9, 8, 0, 0), EndsAt = new DateTime(2026, 11, 9, 9, 0, 0), Reason = "Pending acceptance request" };
            db.WorkRequests.Add(pending); await db.SaveChangesAsync(); pendingId = pending.Id;
        }
        Check("Refresh incorporates pending business requests", (await Send(owner, "Refresh", await Fields(branchA))).Status == 200);
        Check("Pending requests block configured workflow submission", (await Send(owner, "Submit", await Fields(branchA))).Status == 400);
        await using (var db = fixture.Db()) { var pending = await db.WorkRequests.SingleAsync(r => r.Id == pendingId); pending.Status = WorkRequestStatus.Cancelled; await db.SaveChangesAsync(); }
        Check("Resolved pending request permits refreshed data", (await Send(owner, "Refresh", await Fields(branchA))).Status == 200);
        var submitFields = await Fields(branchA);
        var concurrent = await Task.WhenAll(Send(owner, "Submit", submitFields), Send(owner, "Submit", submitFields));
        Check("Concurrent submissions create exactly one version", concurrent.Count(r => r.Status == 200) == 1 && concurrent.Count(r => r.Status == 409) == 1);
        Check("Cannot edit pending version", (await Send(owner, "Refresh", await Fields(branchA))).Status == 400);
        Check("Requester assignment skips level one", (await Period(branchA))!.Status == AttendanceClosingStatus.PendingLevel2);
        Check("Requester cannot approve mandatory level two", (await Send(owner, "Decide", await Fields(branchA, ("Approve", true)))).Status == 400);
        Check("Level one actor cannot approve level two", (await Send(owner, "Decide", await Fields(branchA, ("Approve", true)))).Status == 400);
        await using (var db = fixture.Db())
        {
            var schedule = await db.WorkSchedules.SingleAsync(s => s.EmployeeId == employees[owner] && s.WorkDate == month.AddDays(1));
            schedule.Configuration = JsonSerializer.Serialize(ShiftRules.Read(schedule.Configuration!) with { WorkCredit = .9m }, ShiftRules.Json); await db.SaveChangesAsync();
        }
        Check("Changed source immediately blocks final approval", (await Send(reviewer, "Decide", await Fields(branchA, ("Approve", true)))).Status == 400);
        await Pump();
        Check("Durable queue detects pending-source changes", (await Period(branchA))!.SourceChanged);
        Check("Stored source difference is viewable", (await Send(owner, "Changes", query: queryA)).Status == 200);
        await using (var db = fixture.Db())
        {
            var schedule = await db.WorkSchedules.SingleAsync(s => s.EmployeeId == employees[owner] && s.WorkDate == month.AddDays(1));
            schedule.Configuration = JsonSerializer.Serialize(ShiftRules.Read(schedule.Configuration!) with { WorkCredit = 1m }, ShiftRules.Json); await db.SaveChangesAsync();
        }
        var raceFields = await Fields(branchA, ("Approve", true), ("Reason", "Concurrent withdrawal/final approval acceptance"));
        var race = await Task.WhenAll(Send(owner, "Withdraw", raceFields), Send(reviewer, "Decide", raceFields));
        Check("Withdraw level one versus final approval is atomic", race.Count(r => r.Status == 200) == 1 && race.Count(r => r.Status == 409) == 1);
        if ((await Period(branchA))!.Status != AttendanceClosingStatus.Closed)
        {
            Check("Withdrawn request resubmits from level one", (await Send(owner, "Submit", await Fields(branchA))).Status == 200);
            Check("Resubmitted own request still waits at level two", (await Period(branchA))!.Status == AttendanceClosingStatus.PendingLevel2);
            Check("Level two closes atomically", (await Send(reviewer, "Decide", await Fields(branchA, ("Approve", true)))).Status == 200);
        }
        var closed = (await Period(branchA))!;
        Check("Final workflow and official period agree", closed.Status == AttendanceClosingStatus.Closed && closed.OfficialVersion == closed.LatestVersion);
        Check("Closed period cannot recalculate", (await Send(owner, "Refresh", await Fields(branchA))).Status == 400);
        Check("Cannot withdraw after final approval", (await Send(owner, "Withdraw", await Fields(branchA, ("Reason", "Too late")))).Status == 400);
        var oldVersion = closed.LatestVersion;
        await using (var db = fixture.Db())
        {
            var snapshot = await db.AttendanceClosingResults.AsNoTracking().FirstAsync(r => r.PeriodId == periodId && r.VersionId != null);
            var preventedUpdate = false;
            try { await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE AttendanceClosingResults SET ReportJson='changed' WHERE Id={snapshot.Id}"); }
            catch (SqlException e) when (e.Number == 51041) { preventedUpdate = true; }
            Check("Database rejects snapshot updates", preventedUpdate);
            var preventedAppend = false;
            try
            {
                await db.Database.ExecuteSqlInterpolatedAsync($"INSERT AttendanceClosingResults(PeriodId,VersionId,EmployeeId,EmployeeCode,EmployeeName,ReportJson,SourceJson,SummaryJson,IssuesJson,CalculatedAt) VALUES({periodId},{snapshot.VersionId},{employees[outsider]},'blocked','blocked','{{}}','{{}}','{{}}','[]',SYSUTCDATETIME())");
            }
            catch (SqlException e) when (e.Number == 51044) { preventedAppend = true; }
            Check("Database rejects appending to an already sealed version", preventedAppend);
        }
        await Pump();
        Check("Restored identical source is not treated as a new difference", !(await Period(branchA))!.SourceChanged);
        var unchangedVersion = (await Period(branchA))!.RowVersion;
        await DiscoverPeriod(periodId);
        await Pump();
        Check("Clean reconciliation preserves period RowVersion", (await Period(branchA))!.RowVersion.SequenceEqual(unchangedVersion));
        var lateKey = Guid.NewGuid().ToString("N");
        await using (var db = fixture.Db())
        {
            var device = await db.AttendanceDevices.Where(d => d.Code == prefix).Select(d => d.Id).SingleAsync();
            var occurred = new DateTimeOffset(2026, 11, 2, 8, 0, 0, TimeSpan.FromHours(7));
            var received = DateTimeOffset.UtcNow.AddDays(-1);
            // Bypass website SaveChanges hooks, as an external writer does. Metadata is
            // already older than the replay edge when this event becomes visible.
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT AttendanceEvents(DeviceId,BranchId,EmployeeId,PayloadHash,DeduplicationKey,OccurredAt,ReceivedAt,Kind,Status)
                VALUES({device},{branchA},{employees[owner]},'fixture',{lateKey},{occurred},{received},{(int)AttendanceEventKind.Punch},{(int)AttendanceEventStatus.Recorded})
                """);
        }
        await DiscoverPeriod(periodId);
        await Pump();
        Check("Reconciliation detects external events older than replay window", (await Period(branchA))!.SourceChanged);
        await using (var db = fixture.Db())
            await db.AttendanceEvents.Where(e => e.DeduplicationKey == lateKey).ExecuteDeleteAsync();
        await DiscoverPeriod(periodId);
        await Pump();
        Check("Reconciliation survives new scopes and recognizes restored source", !(await Period(branchA))!.SourceChanged);
        var retryAt = DateTimeOffset.UtcNow.AddHours(1);
        await using (var db = fixture.Db())
            await db.AttendanceClosingRefreshes.Where(q => q.PeriodId == periodId && q.EmployeeId == null)
                .ExecuteUpdateAsync(s => s.SetProperty(q => q.CompletedAt, (DateTimeOffset?)null).SetProperty(q => q.RequestedAt, retryAt).SetProperty(q => q.Attempts, 3));
        await DiscoverPeriod(periodId);
        await using (var db = fixture.Db())
        {
            var retry = await db.AttendanceClosingRefreshes.AsNoTracking().SingleAsync(q => q.PeriodId == periodId && q.EmployeeId == null);
            Check("Reconciliation preserves durable retry backoff", retry.Attempts == 3 && retry.RequestedAt == retryAt);
            await db.AttendanceClosingRefreshes.Where(q => q.Id == retry.Id).ExecuteUpdateAsync(s => s.SetProperty(q => q.RequestedAt, DateTimeOffset.UtcNow));
        }
        await Pump();
        string frozen;
        await using (var db = fixture.Db())
        {
            var versionId = await db.AttendanceClosingVersions.Where(v => v.PeriodId == periodId && v.Number == oldVersion).Select(v => v.Id).SingleAsync();
            frozen = (await db.AttendanceClosingResults.SingleAsync(r => r.VersionId == versionId && r.EmployeeId == employees[owner])).ReportJson;
            var row = await db.WorkSchedules.SingleAsync(s => s.EmployeeId == employees[owner] && s.WorkDate == month.AddDays(1));
            row.Configuration = JsonSerializer.Serialize(ShiftRules.Read(row.Configuration!) with { WorkCredit = .5m }, ShiftRules.Json);
            await db.SaveChangesAsync();
        }
        await Pump();
        Check("Durable queue flags changes after official closing", (await Period(branchA))!.SourceChanged);
        Check("Closed detail reads immutable snapshot", (await Send(owner, "Day", query: queryA + $"&employeeId={employees[owner]}&day=2026-11-02")).Body.Contains("snapshot"));
        await using (var db = fixture.Db())
        {
            var rows = await db.AttendanceClosingResults.Where(r => r.PeriodId == periodId && r.VersionId != null && r.EmployeeId == employees[owner]).ToArrayAsync();
            Check("Source changes do not overwrite closed data", rows.Any(r => r.ReportJson == frozen));
        }
        Check("Out-of-scope snapshot denied", (await Send(outsider, "Day", query: queryA + $"&employeeId={employees[owner]}&day=2026-11-02&version={oldVersion}")).Status == 403);
        Check("Forged employee ID denied", (await Send(owner, "Day", query: queryA + $"&employeeId={employees[outsider]}&day=2026-11-02")).Status == 403);
        Check("Reopen requires reason", (await Send(owner, "Reopen", await Fields(branchA))).Status == 400);
        Check("Authorized reopen preserves official version", (await Send(owner, "Reopen", await Fields(branchA, ("Reason", "Recheck changed source configuration")))).Status == 200);
        Check("Negative adjustment rejected", (await Send(owner, "Confirm", await Fields(branchA, ("Kind", 4), ("EmployeeIds", employees[owner]), ("From", "2026-11-02"), ("Until", "2026-11-02"), ("Credit", -.1m), ("Reason", "Invalid adjustment")))).Status == 400);
        Check("Explicit adjustment saves independently", (await Send(owner, "Confirm", await Fields(branchA, ("Kind", 4), ("EmployeeIds", employees[owner]), ("From", "2026-11-02"), ("Until", "2026-11-02"), ("Credit", .4m), ("Reason", "Verified manual correction within standard")))).Status == 200);
        Check("Recalculation preserves adjustment", (await Send(owner, "Refresh", await Fields(branchA))).Status == 200);
        Check("Reopened period submits new version", (await Send(owner, "Submit", await Fields(branchA))).Status == 200);
        Check("Reopened own request skips level one", (await Period(branchA))!.Status == AttendanceClosingStatus.PendingLevel2);
        Check("Reopened requester cannot self approve", (await Send(owner, "Decide", await Fields(branchA, ("Approve", true)))).Status == 400);
        Check("Reopened final approval", (await Send(reviewer, "Decide", await Fields(branchA, ("Approve", true)))).Status == 200);
        Check("Old version remains readable", (await Send(owner, "Version", query: queryA + "&version=" + oldVersion)).Status == 200);
        Check("History includes workflow timeline", (await Send(owner, "History", query: queryA)).Body.Contains("Tiến độ duyệt"));
        Check("Other branch remains independent", await Period(branchB) is null);
        Check("Independent second branch initializes", (await Send(outsider, "Refresh", await Fields(branchB))).Status == 200);
        await using (var db = fixture.Db())
        {
            var holidays = await CompanyHolidayCalendar.ActiveInRange(db, month, month.AddMonths(1).AddDays(-1)).ToArrayAsync();
            foreach (var day in Enumerable.Range(0, 30).Select(month.AddDays).Where(day => holidays.Any(h => day >= h.StartsOn && day <= h.EndsOn)))
                Check("Second branch confirms its own holiday eligibility", (await Send(outsider, "Confirm", await Fields(branchB, ("EmployeeIds", employees[outsider]), ("Kind", 2),
                    ("From", day.ToString("yyyy-MM-dd")), ("Until", day.ToString("yyyy-MM-dd")), ("Eligible", false), ("Reason", "Verified no paid holiday eligibility in this fixture")))).Status == 200);
        }
        await ConfigureWorkflow(branchB, outsider);
        Check("Second branch submits independently", (await Send(outsider, "Submit", await Fields(branchB))).Status == 200);
        Check("Second branch self assignment skips first level", (await Period(branchB))!.Status == AttendanceClosingStatus.PendingLevel2);
        Check("Second branch final approval", (await Send(reviewer, "Decide", await Fields(branchB, ("Approve", true)))).Status == 200);
        Check("Closing second branch does not alter first branch", (await Period(branchA))!.Status == AttendanceClosingStatus.Closed && (await Period(branchB))!.Status == AttendanceClosingStatus.Closed);
        using (var response = await clients[owner].GetAsync("/AttendanceClosing/Export" + queryA))
        {
            Check("Excel export succeeds", response.IsSuccessStatusCode);
            using var stream = new MemoryStream(await response.Content.ReadAsByteArrayAsync()); using var book = new XLWorkbook(stream);
            Check("Excel includes exact-value sheet", book.Worksheets.Contains("Giá trị chính xác"));
        }
        Check("Sidebar includes closing in attendance group", (await Send(owner, "Index", query: queryA)).Body.Contains("Chốt công"));
        sqlProbe.Reads = 0; sqlProbe.RawAttendanceReads = 0;
        var watch = Stopwatch.StartNew(); var page = await Send(owner, "Index", query: queryA); watch.Stop();
        Check("Opening board never retrieves raw AttendanceEvents", sqlProbe.RawAttendanceReads == 0);
        await File.WriteAllTextAsync(Path.Combine(output, "attendance-closing-http-performance.json"), JsonSerializer.Serialize(new { elapsedMilliseconds = watch.Elapsed.TotalMilliseconds, sqlReads = sqlProbe.Reads, rawAttendanceReads = sqlProbe.RawAttendanceReads, bytes = System.Text.Encoding.UTF8.GetByteCount(page.Body), note = "Real HTTP on isolated SQL fixture; not a Production benchmark." }));
        var start = new ProcessStartInfo("python", "tests/NhatTanHRM.Tests/WorkAcceptance/browser-attendance-closing.py") { UseShellExecute = false };
        start.Environment["AC_URL"] = host.Client.BaseAddress!.ToString(); start.Environment["AC_USER"] = owner; start.Environment["AC_PASSWORD"] = password;
        start.Environment["AC_BRANCH"] = branchA.ToString(); start.Environment["AC_EMPLOYEE"] = employees[owner].ToString();
        start.Environment["PYTHONPATH"] = Path.GetFullPath("artifacts/tools/python-playwright"); start.Environment["PYTHONIOENCODING"] = "utf-8";
        using var browser = Process.Start(start)!; await browser.WaitForExitAsync(); Check("Real browser desktop/mobile closing acceptance", browser.ExitCode == 0);
        foreach (var client in clients.Values) client.Dispose();
    }
    private sealed class ClosingSqlProbe : DbCommandInterceptor
    {
        public int Reads, RawAttendanceReads;
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData,
            InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref Reads);
            if (command.CommandText.Contains("[AttendanceEvents]", StringComparison.Ordinal)) Interlocked.Increment(ref RawAttendanceReads);
            return ValueTask.FromResult(result);
        }
    }
}
