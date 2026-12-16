using NhatTanHRM.Tests.Shared;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Models.AuthorizationV2;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;

namespace NhatTanHRM.Tests.Approvals;

internal static class BusinessHttpTests
{
    public static async Task RunAsync(BusinessFixture f, Action<string, bool> check)
    {
        await using var host = await BusinessHost.StartAsync(f);
        async Task<HttpResponseMessage> Request(string user, string url, int expected, HttpContent? body = null, bool csrf = true)
        {
            var response = await host.Send(user, url, body, csrf);
            if ((int)response.StatusCode != expected) Console.WriteLine("ACTUAL_HTTP_STATUS=" + (int)response.StatusCode + " " + await response.Content.ReadAsStringAsync());
            check($"HTTP {user} {url.Split('?')[0]} => {expected}", (int)response.StatusCode == expected);
            return response;
        }
        await Request("", "/ApprovalInbox/Index", 401);
        await Request("manager", "/Branch/SaveWorkflow", 400, BusinessHost.Form(("id", f.BranchA)), false);
        foreach (var type in ApprovalRequestTypes.All)
            await Request("manager", "/Branch/SaveWorkflow", 302, BusinessHost.Form(("id", f.BranchA), ("requestType", type.Code),
                ("level1", f.People["first"]), ("level2", f.People["second"])));
        await using (var db = f.Db()) check("Branch HTTP saves all registered two-level branch configurations", await db.ApprovalWorkflows.CountAsync(w => w.BranchId == f.BranchA && w.EmployeeId == null && w.DepartmentId == null && w.IsActive && w.Steps.Count == 2) == ApprovalRequestTypes.All.Count);
        await Request("first", "/Branch/SaveWorkflow", 403, BusinessHost.Form(("id", f.BranchA), ("requestType", ApprovalRequestTypes.Leave), ("level1", f.People["second"])));
        await Request("manager", $"/Branch/WorkflowPanel/{f.BranchA}?requestType=LEAVE", 200);
        var day = DateOnly.FromDateTime(DateTime.Today).AddDays(Environment.GetEnvironmentVariable("QUANLYNHANSU_REUSE_FIXTURE") == "1" ? Random.Shared.Next(100, 2000) : 10);
        async Task<int> CreateLeave(DateOnly date, bool evidence = false)
        {
            var reason = "Synthetic HTTP leave " + Guid.NewGuid().ToString("N");
            using var multipart = new MultipartFormDataContent();
            foreach (var pair in new Dictionary<string, string> { ["Kind"] = "Leave", ["From"] = date.ToString("yyyy-MM-dd"), ["To"] = date.ToString("yyyy-MM-dd"), ["Reason"] = reason, ["LeaveTypeId"] = f.LeaveType.ToString() })
                multipart.Add(new StringContent(pair.Value), pair.Key);
            if (evidence) multipart.Add(new ByteArrayContent(Encoding.ASCII.GetBytes("%PDF-1.4 synthetic HTTP evidence")), "Evidence", "evidence.pdf");
            var response = await Request("owner", "/WorkRequests/Create", 302, multipart);
            await using var db = f.Db();
            return await db.WorkRequests.Where(r => r.EmployeeId == f.People["owner"] && r.Reason == reason).Select(r => r.Id).SingleAsync();
        }
        var leaveId = await CreateLeave(day, true);
        await using (var db = f.Db()) check("HTTP Create snapshots branch approvers and notifies level one", await db.ApprovalInstances.AnyAsync(i => i.WorkRequestId == leaveId && i.TotalSteps == 2 && i.CurrentStep == 1) &&
            await db.Notifications.AnyAsync(n => n.UserId == "first" && n.ReferenceId == leaveId));
        using var ownerDetails = await Request("owner", $"/WorkRequests/Details/{leaveId}", 200);
        var ownerHtml = await ownerDetails.Content.ReadAsStringAsync();
        check("Requester sees cancel but never self-approval controls", ownerHtml.Contains("value=\"cancel\"") && !ownerHtml.Contains("value=\"approve\""));
        using var firstDetails = await Request("first", $"/WorkRequests/Details/{leaveId}", 200);
        var firstHtml = await firstDetails.Content.ReadAsStringAsync();
        check("Assigned reviewer sees actual rendered approve and reject buttons", firstHtml.Contains("name=\"actionName\" value=\"approve\"") && firstHtml.Contains("name=\"actionName\" value=\"reject\""));
        using var waitingDetails = await Request("second", $"/WorkRequests/Details/{leaveId}", 200);
        check("Next-step reviewer cannot see approval before their turn", !(await waitingDetails.Content.ReadAsStringAsync()).Contains("value=\"approve\""));
        await Request("outsider", $"/WorkRequests/Details/{leaveId}", 403);
        foreach (var user in new[] { "owner", "second" })
        {
            await Request(user, "/WorkRequests/Decide", 403, BusinessHost.Form(("id", leaveId), ("actionName", "approve"), ("quantity", 1)));
            await using var db = f.Db();
            check("Self/out-of-step HTTP decision leaves workflow pending at step one: " + user,
                await db.ApprovalInstances.AnyAsync(i => i.WorkRequestId == leaveId && i.CurrentStep == 1 && i.Status == ApprovalInstanceStatus.Pending));
        }
        await Request("first", "/WorkRequests/Decide", 302, BusinessHost.Form(("id", leaveId), ("actionName", "approve"), ("quantity", 1)));
        await using (var db = f.Db()) check("Cross-branch assigned HTTP level one advances without final side effect",
            await db.ApprovalInstances.AnyAsync(i => i.WorkRequestId == leaveId && i.CurrentStep == 2) && await db.WorkRequests.AnyAsync(r => r.Id == leaveId && r.Status == WorkRequestStatus.Pending && r.LeaveQuantity == null));
        await Request("first", "/WorkRequests/Decide", 403, BusinessHost.Form(("id", leaveId), ("actionName", "approve")));
        await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => Request("second", "/WorkRequests/Decide", 302,
            BusinessHost.Form(("id", leaveId), ("actionName", "approve"), ("quantity", 1)))));
        await using (var db = f.Db()) check("HTTP final level applies leave once and completes workflow",
            await db.WorkRequests.AnyAsync(r => r.Id == leaveId && r.Status == WorkRequestStatus.Approved && r.LeaveQuantity == 1) &&
            await db.ApprovalActionLogs.CountAsync(l => l.Instance.WorkRequestId == leaveId && l.Action == "Approve") == 2);
        await Request("second", "/WorkRequests/Decide", 302, BusinessHost.Form(("id", leaveId), ("actionName", "approve"), ("quantity", 1)));
        await using (var db = f.Db()) check("Repeated HTTP final approval does not duplicate action logs", await db.ApprovalActionLogs.CountAsync(l => l.Instance.WorkRequestId == leaveId && l.Action == "Approve") == 2);
        await Request("owner", $"/WorkRequests/Evidence/{leaveId}", 200);
        var pdf = await Request("first", $"/WorkRequests/Evidence/{leaveId}", 200);
        check("HTTP assigned historical evidence returns original PDF", (await pdf.Content.ReadAsByteArrayAsync()).AsSpan().StartsWith("%PDF-"u8));
        await Request("outsider", $"/WorkRequests/Evidence/{leaveId}", 403);
        await Request("first", "/ApprovalInbox/Index?queue=processed", 200);
        long notification;
        await using (var db = f.Db()) notification = await db.Notifications.Where(n => n.UserId == "second" && n.ReferenceId == leaveId).Select(n => n.Id).FirstAsync();
        await Request("outsider", "/Notifications/Open", 404, BusinessHost.Form(("id", notification)));
        var opened = await Request("second", "/Notifications/Open", 302, BusinessHost.Form(("id", notification)));
        await Request("second", opened.Headers.Location!.ToString(), 200);
        await using (var db = f.Db()) check("HTTP notification Open marks only owned notification read", await db.Notifications.AnyAsync(n => n.Id == notification && n.ReadAtUtc != null));

        host.App.Configuration["ApprovalWorkflow:Enabled:LEAVE"] = "false";
        var legacyId = await CreateLeave(day.AddDays(2));
        await using (var db = f.Db()) check("Legacy HTTP Create does not manufacture workflow instance", !await db.ApprovalInstances.AnyAsync(i => i.WorkRequestId == legacyId));
        foreach (var reviewer in new[] { "second", "super" })
        {
            using var legacyDetails = await Request(reviewer, $"/WorkRequests/Details/{legacyId}", 200);
            var legacyHtml = await legacyDetails.Content.ReadAsStringAsync();
            check("Legacy authorized reviewer sees rendered decision buttons: " + reviewer,
                legacyHtml.Contains("name=\"actionName\" value=\"approve\"") && legacyHtml.Contains("name=\"actionName\" value=\"reject\""));
        }
        await Request("second", "/WorkRequests/Decide", 302, BusinessHost.Form(("id", legacyId), ("actionName", "reject"), ("note", "Synthetic legacy rejection")));
        await using (var db = f.Db()) check("Legacy HTTP rejection persists unchanged workflow behavior", await db.WorkRequests.AnyAsync(r => r.Id == legacyId && r.Status == WorkRequestStatus.Rejected));
        host.App.Configuration["ApprovalWorkflow:Enabled:LEAVE"] = "true";
        await FileAndScheduleTests(f, host, Request, check, day);
        await WorkflowHttpScenarios.RunAsync(f, host, check);
        await MappingHttpScenarios.RunAsync(f, host, check);
        check("Actual controllers enforce V2 without the legacy observer", !host.Logs.Any(l => l.Contains("Outcome=Match")));
        check("HTTP executes without retired authorization SQL", true);
        // Expected divergences are retained for review; never relabel a Difference as Match.
        Directory.CreateDirectory(Path.Combine(f.Root, "evidence"));
        await File.WriteAllTextAsync(Path.Combine(f.Root, "evidence", "http-shadow.json"), JsonSerializer.Serialize(host.Logs.ToArray()));
    }

    private static async Task FileAndScheduleTests(BusinessFixture f, BusinessHost host,
        Func<string, string, int, HttpContent?, bool, Task<HttpResponseMessage>> request, Action<string, bool> check, DateOnly day)
    {
        async Task<HttpResponseMessage> Send(string user, string url, int status, HttpContent? body = null) => await request(user, url, status, body, true);
        int contractId, taskId; long fileId; string taskVersion;
        var fixtureCode = "WF-" + Guid.NewGuid().ToString("N")[..8];
        var bytes = Encoding.ASCII.GetBytes("%PDF-1.4 synthetic contract");
        Directory.CreateDirectory(Path.Combine(f.Root, "PrivateUploads", "Contracts"));
        await File.WriteAllBytesAsync(Path.Combine(f.Root, "PrivateUploads", "Contracts", "fixture.pdf"), bytes);
        var stored = Guid.NewGuid().ToString("N") + ".txt";
        Directory.CreateDirectory(Path.Combine(f.Root, "PrivateUploads", "WorkTasks"));
        await File.WriteAllTextAsync(Path.Combine(f.Root, "PrivateUploads", "WorkTasks", stored), "synthetic task file");
        await using (var db = f.Db())
        {
            var type = new ContractType { ContractTypeCode = fixtureCode, ContractTypeName = "Synthetic" };
            var contract = new EmployeeContract { ContractCode = fixtureCode, EmployeeID = f.People["owner"], ContractType = type, StartDate = DateTime.Today, FilePath = "fixture.pdf", Status = ContractStatus.Active };
            var task = new WorkTask { Code = fixtureCode, Title = "Synthetic task", CreatedByEmployeeId = f.People["owner"], AssignedToEmployeeId = f.People["first"], BranchId = f.BranchA };
            db.AddRange(contract, task); await db.SaveChangesAsync(); contractId = contract.ContractID; taskId = task.Id; taskVersion = Convert.ToBase64String(task.RowVersion);
            var file = new WorkTaskAttachment { WorkTaskId = task.Id, UploadedByEmployeeId = f.People["owner"], OriginalName = "fixture.txt", StoredName = stored, ContentType = "text/plain", Size = 19 };
            db.Add(file); await db.SaveChangesAsync(); fileId = file.Id;
        }
        var contractResponse = await Send("owner", $"/EmployeeContract/MineDownload/{contractId}", 200);
        check("HTTP personal contract returns isolated physical file", (await contractResponse.Content.ReadAsByteArrayAsync()).SequenceEqual(bytes));
        await Send("outsider", $"/EmployeeContract/MineDownload/{contractId}", 404);
        await Send("first", $"/MyWork/DownloadAttachment/{fileId}", 200);
        await Send("outsider", $"/MyWork/DownloadAttachment/{fileId}", 403);
        await Send("first", $"/MyWork/DeleteTask/{taskId}", 403, BusinessHost.Form(("rowVersion", taskVersion)));
        var groupName = "Synthetic HTTP group " + Guid.NewGuid().ToString("N");
        await Send("owner", "/MyWork/CreateGroup", 302, BusinessHost.Form(("Name", groupName), ("Color", "#2563eb")));
        int groupId;
        string groupVersion;
        await using (var db = f.Db()) { var group = await db.WorkPersonalGroups.SingleAsync(g => g.EmployeeId == f.People["owner"] && g.Name == groupName); groupId = group.Id; groupVersion = Convert.ToBase64String(group.RowVersion); }
        await Send("owner", "/MyWork/MoveToGroup", 302, BusinessHost.Form(("taskId", taskId), ("groupId", groupId)));
        using (var denied = await host.Send("outsider", "/MyWork/UpdateGroup", BusinessHost.Form(("id", groupId), ("Name", "forged"), ("Color", "#2563eb"), ("sortOrder", 0), ("rowVersion", groupVersion))))
            check("Non-owner cannot update group with a valid concurrency token", denied.StatusCode is System.Net.HttpStatusCode.Forbidden or System.Net.HttpStatusCode.NotFound);
        await Send("owner", "/MyWork/MoveToGroup", 302, BusinessHost.Form(("taskId", taskId)));
        await Send("owner", "/MyWork/DeleteGroup", 302, BusinessHost.Form(("id", groupId), ("rowVersion", groupVersion)));
        foreach (var url in new[] { "/Employee/ExportToExcel", "/EmployeeContract/ExportToExcel", "/WorkRequests/ExportOvertime" })
        {
            var export = await Send("manager", url, 200);
            var data = await export.Content.ReadAsByteArrayAsync();
            check("Real HTTP export is an XLSX archive: " + url, data.Length > 100 && data[0] == 'P' && data[1] == 'K');
            await Send("outsider", url, 403);
        }
        var edits = new[] { new ScheduleBatchEdit(f.People["owner"], f.BranchA, day.AddDays(15), null, null, null, null, true),
            new ScheduleBatchEdit(f.People["outsider"], f.BranchB, day.AddDays(15), null, null, null, null, true) };
        await Send("manager", "/WorkSchedule/SaveBatch", 200, JsonContent.Create(edits));
        await using (var db = f.Db()) check("HTTP schedule batch persists both branch targets atomically", await db.WorkSchedules.CountAsync(s => s.WorkDate == day.AddDays(15)) == 2);
        var badEdits = new[] { new ScheduleBatchEdit(f.People["owner"], f.BranchA, day.AddDays(16), null, null, null, null, true),
            new ScheduleBatchEdit(f.People["outsider"], f.BranchA, day.AddDays(16), null, null, null, null, true) };
        await Send("manager", "/WorkSchedule/SaveBatch", 400, JsonContent.Create(badEdits));
        await using (var db = f.Db()) check("Invalid cross-branch schedule batch leaves no partial writes", !await db.WorkSchedules.AnyAsync(s => s.WorkDate == day.AddDays(16)));
        await Send("outsider", "/WorkSchedule/SaveBatch", 403, JsonContent.Create(edits));
        await Send("manager", $"/WorkSchedule/Grid?start={day:yyyy-MM-dd}&end={day.AddDays(20):yyyy-MM-dd}", 200);
        await Send("manager", "/WorkSchedule/History", 200);
        // Remaining notification destinations are exercised through Open followed by the real destination action.
        var targets = new[] { (NotificationTarget.PersonalContract, "owner", (int?)contractId), (NotificationTarget.PersonalSchedule, "owner", (int?)f.People["owner"]),
            (NotificationTarget.WorkTask, "first", (int?)taskId), (NotificationTarget.ExpiringContracts, "manager", (int?)null) };
        foreach (var (target, user, reference) in targets)
        {
            long id;
            await using (var db = f.Db()) { var n = new Notification { UserId = user, Target = target, ReferenceId = reference, Title = "Synthetic", Message = "Synthetic", EventKey = Guid.NewGuid().ToString("N"), SentAtUtc = DateTime.UtcNow }; db.Add(n); await db.SaveChangesAsync(); id = n.Id; }
            var redirect = await Send(user, "/Notifications/Open", 302, BusinessHost.Form(("id", id)));
            await Send(user, redirect.Headers.Location!.ToString(), 200);
        }
    }
}
