using System.Diagnostics;
namespace NhatTanWebsite.Tests.UnifiedStudio;
internal static class BrowserChecks
{
    public static async Task Run()
    {
        var start=new ProcessStartInfo(Environment.GetEnvironmentVariable("WEBSITE_NODE_EXECUTABLE")??"node"){WorkingDirectory=TestPaths.WorkspaceRoot,UseShellExecute=false};
        start.ArgumentList.Add(Path.Combine(TestPaths.WorkspaceRoot,"tests","UnifiedStudio","browser.cjs"));
        start.Environment["WEBSITE_TEST_ASSEMBLY"]=TestPaths.WebAssembly;
        using var process=Process.Start(start)??throw new InvalidOperationException("Unable to start isolated Studio checks.");
        using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(6));
        try{await process.WaitForExitAsync(timeout.Token);}catch(OperationCanceledException){process.Kill(true);throw new TimeoutException("Isolated Studio checks timed out.");}
        if(process.ExitCode!=0)throw new InvalidOperationException("Isolated Studio checks failed.");
    }
}
