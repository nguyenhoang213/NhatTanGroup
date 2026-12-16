
namespace NhatTanHRM.Tests.Approvals;

internal static class Suite
{
    public static async Task RunAsync(string[] args)
    {

await WorkflowAcceptance.RunAsync(args.Contains("--serve-workflow"));

    }
}

