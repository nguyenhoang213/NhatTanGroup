using System.Diagnostics;

namespace NhatTanWebsite.Tests.HospitalityHome;

internal static class BrowserChecks
{
    public static async Task Run(bool import=false,bool live=false)
    {
        var start=new ProcessStartInfo(Environment.GetEnvironmentVariable("WEBSITE_NODE_EXECUTABLE")??"node")
        {WorkingDirectory=TestPaths.WorkspaceRoot,UseShellExecute=false};
        start.ArgumentList.Add(Path.Combine(TestPaths.WorkspaceRoot,"tests","HospitalityHome","browser.cjs"));
        if(import)start.ArgumentList.Add("--import");
        if(live)start.ArgumentList.Add("--live");
        start.Environment["WEBSITE_TEST_ASSEMBLY"]=TestPaths.WebAssembly;
        using var process=Process.Start(start)??throw new InvalidOperationException("Unable to start homepage checks.");
        using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(3));
        try {await process.WaitForExitAsync(timeout.Token);}
        catch(OperationCanceledException){process.Kill(true);throw new TimeoutException("Homepage checks timed out.");}
        if(process.ExitCode!=0)throw new InvalidOperationException("Homepage browser checks failed.");
    }
}
