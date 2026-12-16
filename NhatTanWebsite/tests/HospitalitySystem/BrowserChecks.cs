using System.Diagnostics;
namespace NhatTanWebsite.Tests.HospitalitySystem;
internal static class BrowserChecks
{
    public static async Task Run(bool header=false,bool live=false)
    {
        var start=new ProcessStartInfo(Environment.GetEnvironmentVariable("WEBSITE_NODE_EXECUTABLE")??"node"){WorkingDirectory=TestPaths.WorkspaceRoot,UseShellExecute=false};
        start.ArgumentList.Add(Path.Combine(TestPaths.WorkspaceRoot,"tests","HospitalitySystem","browser.cjs"));
        if(header)start.ArgumentList.Add("--header");if(live)start.ArgumentList.Add("--live");
        start.Environment["WEBSITE_TEST_ASSEMBLY"]=TestPaths.WebAssembly;
        using var process=Process.Start(start)??throw new InvalidOperationException("Unable to start system design checks.");
        using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(5));
        try{await process.WaitForExitAsync(timeout.Token);}catch(OperationCanceledException){process.Kill(true);throw new TimeoutException("System design checks timed out.");}
        if(process.ExitCode!=0)throw new InvalidOperationException("System design checks failed.");
    }
}
