using System.Diagnostics;

namespace NhatTanWebsite.Tests.HospitalityAbout;

internal static class BrowserChecks
{
    public static async Task Run(bool localPreview=false,bool cmsImport=false)
    {
        var start=new ProcessStartInfo(Environment.GetEnvironmentVariable("WEBSITE_NODE_EXECUTABLE")??"node")
        {WorkingDirectory=TestPaths.WorkspaceRoot,UseShellExecute=false};
        start.ArgumentList.Add(Path.Combine(TestPaths.WorkspaceRoot,"tests","HospitalityAbout","browser.cjs"));
        if(localPreview)start.ArgumentList.Add("--local-preview");
        if(cmsImport)start.ArgumentList.Add("--cms-import");
        start.Environment["WEBSITE_TEST_ASSEMBLY"]=TestPaths.WebAssembly;
        using var process=Process.Start(start)??throw new InvalidOperationException("Unable to start browser checks.");
        using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(3));
        try { await process.WaitForExitAsync(timeout.Token); }
        catch(OperationCanceledException){process.Kill(true);throw new TimeoutException("About browser checks timed out.");}
        if(process.ExitCode!=0)throw new InvalidOperationException("About browser checks failed.");
    }
}
