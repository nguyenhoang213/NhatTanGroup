using NhatTanHRM.Tests.Shared;
using System.Net;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;

namespace NhatTanHRM.Tests.Approvals;

internal static class WorkflowInboxAcceptance
{
    public static async Task RunAsync(BusinessFixture f, BusinessHost host, Action<string, bool> check)
    {
        await using var db = f.Db();
        var workflowId = await db.ApprovalWorkflows.Where(w => w.RequestTypeCode == "LEAVE").Select(w => w.Id).FirstAsync();
        var day = new DateTimeOffset(2026, 11, 20, 12, 0, 0, TimeSpan.FromHours(7));
        for (var n = 0; n < 206; n++)
        {
            var request = new WorkRequest { EmployeeId = f.People["owner"], BranchId = f.BranchA, Kind = WorkRequestKind.Leave,
                StartsAt = day.DateTime, EndsAt = day.AddHours(1).DateTime, Reason = "Inbox paging probe", Status = WorkRequestStatus.Pending };
            db.Add(new ApprovalInstance { WorkflowId = workflowId, RequestTypeCode = "LEAVE", WorkRequest = request,
                RequesterEmployeeId = f.People["owner"], BranchId = f.BranchA, CreatedAt = day.AddTicks(n), TotalSteps = 1,
                Steps = [new() { StepOrder = 1, Status = ApprovalStepStatus.Pending, Approvers = [new() { EmployeeId = f.People["first"], UserId = "first" }] }] });
        }
        await db.SaveChangesAsync();
        var filter = $"queue=waiting&requestType=LEAVE&branchId={f.BranchA}&from=2026-11-20&to=2026-11-20&keyword=P4-owner";
        async Task<string> Get(string user, string suffix, int status = 200)
        {
            using var response = await host.Send(user, "/ApprovalInbox/Index?" + suffix);
            check("Inbox HTTP " + user + " " + suffix, (int)response.StatusCode == status);
            return WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        }
        var first = await Get("first", filter);
        check("Inbox server filters count every matching record beyond 200", first.Contains("Tổng 206 đơn") && first.Contains("Trang 1 / 9"));
        check("Inbox page holds 25 rows", first.Split(">Chi tiết</a>").Length - 1 == 25);
        var last = await Get("first", filter + "&page=9");
        check("Inbox ninth page reaches final six records", last.Split(">Chi tiết</a>").Length - 1 == 6 && last.Contains("Trang 9 / 9"));
        check("Inbox pager retains all filters", last.Contains("requestType=LEAVE") && last.Contains("keyword=P4-owner") && last.Contains("from=2026-11-20"));
        await Get("outsider", filter, 403);
        var empty = await Get("manager", filter);
        check("Inbox unassigned reviewer cannot see other users' assignments", empty.Contains("Tổng 0 đơn"));
        var wrongBranch = await Get("first", filter.Replace($"branchId={f.BranchA}", $"branchId={f.BranchB}"));
        check("Inbox branch filter excludes nonmatching requests", wrongBranch.Contains("Tổng 0 đơn"));
        await Get("first", "from=2026-12-02&to=2026-12-01", 400);
        await Get("first", "requestType=INVALID", 400);
        await Get("first", "from=invalid", 400);
        var clamped = await Get("first", filter + "&page=2147483647");
        check("Inbox excessive page safely clamps to final page", clamped.Contains("Trang 9 / 9"));
    }
}
