using System.Diagnostics;
using System.Text;

namespace NhatTanWebsite.Tests.VisualBuilder;

internal static class BrowserAcceptance
{
    public static async Task Run(bool fullCatalogue=false,bool liveMap=false,bool signature=false,bool website=false)
    {
        var start=new ProcessStartInfo("python"){WorkingDirectory=TestPaths.WorkspaceRoot,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
        start.ArgumentList.Add(website?Path.Combine(TestPaths.WorkspaceRoot,"tests","browser_acceptance.py"):signature?Path.Combine(TestPaths.WorkspaceRoot,"tests","SignatureDesign","browser.py"):Path.Combine(TestPaths.WorkspaceRoot,"tests","VisualBuilder",liveMap?"map_live.py":"browser_acceptance.py"));
        if(fullCatalogue)start.ArgumentList.Add("--full-catalogue");
        start.Environment["WEBSITE_TEST_ASSEMBLY"]=TestPaths.WebAssembly;
        using var process=Process.Start(start)??throw new InvalidOperationException("Could not start Visual Builder browser acceptance.");
        process.OutputDataReceived+=(_,output)=>{if(output.Data!=null)Console.WriteLine(output.Data);};
        process.ErrorDataReceived+=(_,output)=>{if(output.Data!=null)Console.Error.WriteLine(output.Data);};
        process.BeginOutputReadLine();process.BeginErrorReadLine();
        using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(liveMap?2:fullCatalogue?20:12));
        try{await process.WaitForExitAsync(timeout.Token);}
        catch(OperationCanceledException){if(!process.HasExited)process.Kill(entireProcessTree:true);await process.WaitForExitAsync();throw new TimeoutException("Visual Builder acceptance timed out; its isolated host was stopped.");}
        process.WaitForExit();
        if(process.ExitCode!=0)throw new InvalidOperationException("Visual Builder browser acceptance failed. See artifacts/visual-builder.");
    }
}
