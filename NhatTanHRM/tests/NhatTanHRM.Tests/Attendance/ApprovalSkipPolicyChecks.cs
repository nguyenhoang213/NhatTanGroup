using System.Reflection;
using NhatTanHRM.Models;
using NhatTanHRM.Services;

namespace NhatTanHRM.Tests.Attendance;

internal static class ApprovalSkipPolicyChecks
{
    public static void Run(Action<bool, string> check)
    {
        var method = typeof(ApprovalWorkflowService).GetMethod("BuildSnapshot", BindingFlags.Static | BindingFlags.NonPublic)!;
        var now = DateTimeOffset.UtcNow;
        var users = new Dictionary<int, string> { [1] = "sender", [2] = "first", [3] = "second" };
        ApprovalInstance Snapshot(string type, int[] first, int[] second)
        {
            var workflow = new ApprovalWorkflow { Id = 100, BranchId = 7, RequestTypeCode = type,
                Steps = [new() { StepOrder = 1, Approvers = first.Select(id => new ApprovalWorkflowApprover { EmployeeId = id }).ToList() },
                    new() { StepOrder = 2, Approvers = second.Select(id => new ApprovalWorkflowApprover { EmployeeId = id }).ToList() }] };
            try { return (ApprovalInstance)method.Invoke(null, [workflow, 1, "sender", users, now])!; }
            catch (TargetInvocationException e) when (e.InnerException is RequestRuleException rule) { throw rule; }
        }
        foreach (var type in ApprovalRequestTypes.All.Where(t => t.Code != ApprovalRequestTypes.Payroll))
        {
            foreach (var first in new[] { Array.Empty<int>(), new[] { 1 }, new[] { 1, 2 } })
            {
                var instance = Snapshot(type.Code, first, [3]);
                check(instance.CurrentStep == 2 && instance.TotalSteps == 2 && instance.Status == ApprovalInstanceStatus.Pending &&
                    instance.Steps.Single(s => s.StepOrder == 1) is { Status: ApprovalStepStatus.Skipped, ProcessedByUserId: null } &&
                    instance.Steps.Single(s => s.StepOrder == 2) is { Status: ApprovalStepStatus.Pending, CompletedAt: null } &&
                    instance.ActionLogs.Single().ActorUserId == "sender" && instance.ActionLogs.Single().Action == "SkipLevel1",
                    $"Approval policy: {type.Code} skips empty/self first level and always waits at second ({first.Length})");
            }
            var ordinary = Snapshot(type.Code, [2], [3]);
            check(ordinary.CurrentStep == 1 && ordinary.Steps[0].Status == ApprovalStepStatus.Pending && ordinary.Steps[1].Status == ApprovalStepStatus.Waiting,
                "Approval policy: unrelated first reviewer still processes level one " + type.Code);
            foreach (var second in new[] { Array.Empty<int>(), new[] { 1 } })
            {
                var denied = false;
                try { Snapshot(type.Code, [], second); } catch (RequestRuleException) { denied = true; }
                check(denied, "Approval policy: missing/self-only second level cannot submit " + type.Code);
            }
        }
    }
}
