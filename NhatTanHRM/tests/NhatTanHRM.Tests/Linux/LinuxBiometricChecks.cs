using System.Diagnostics;
using System.IO.Pipes;
using System.Reflection;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using NhatTanHRM.ISUP.Worker;
using NhatTanHRM.Services.Biometrics;

namespace NhatTanHRM.Tests.Linux;

[System.Runtime.Versioning.SupportedOSPlatform("linux")]
internal static class LinuxBiometricChecks
{
    public static async Task RunAsync(string root,Func<ServiceProvider> provider,Action<bool,string> check)
    {
        var state=Path.Combine(root,"lease");
        var config=new IsupOptions{LinuxDeviceTrial=true,LinuxBiometricTrial=true,AlarmSpoolDirectory=state};
        async Task<int> Child()
        {
            var start=Program.CreateProcess("linux");
            start.RedirectStandardOutput=true;start.RedirectStandardError=true;
            start.ArgumentList.Add("--biometric-lease-child");start.ArgumentList.Add(state);
            using var child=Process.Start(start)!;await child.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10));return child.ExitCode;
        }
        using(var lease=BiometricWorkerLease.Acquire(config))
        {
            check(await Child()==2,"Linux biometric lease excludes another actual process");
            check(File.GetUnixFileMode(Path.Combine(state,"biometrics.worker.lock"))==(UnixFileMode.UserRead|UnixFileMode.UserWrite),"Linux biometric lease file is private");
        }
        check(await Child()==0,"Linux biometric lease is released after the owner stops");
        using var first=provider();using var second=provider();
        var firstProtection=first.GetRequiredService<IDataProtectionProvider>();
        var secondProtection=second.GetRequiredService<IDataProtectionProvider>();
        var encrypted=new BiometricTemplateProtector(firstProtection).Protect(42,10,[1,2,3,4]);
        check(new BiometricTemplateProtector(secondProtection).Unprotect(42,10,encrypted).SequenceEqual(new byte[]{1,2,3,4}),"Linux encrypted samples are readable by a second service using the same certificate key ring");
        using var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var server=new NamedPipeServerStream(BiometricPipeClient.PipeName,PipeDirection.InOut,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly);
        var id=Guid.NewGuid();
        var serving=Task.Run(async()=>
        {
            await server.WaitForConnectionAsync(deadline.Token);
            using var reader=new StreamReader(server,leaveOpen:true);using var writer=new StreamWriter(server,leaveOpen:true){AutoFlush=true};
            var protector=secondProtection.CreateProtector(BiometricPipeClient.Purpose);
            var request=JsonSerializer.Deserialize<BiometricPipeRequest>(protector.Unprotect((await reader.ReadLineAsync(deadline.Token))!))!;
            check(request.OperationId==id&&request.ActorUserId=="linux-ram-test","Linux biometric pipe carries the expected operation identity");
            await writer.WriteLineAsync(protector.Protect(JsonSerializer.Serialize(new BiometricPipeReply(request.Nonce,true))).AsMemory(),deadline.Token);
        });
        check(await new BiometricPipeClient(firstProtection).Notify(id,"linux-ram-test",deadline.Token),"Real Linux current-user named pipe authenticates the encrypted request and nonce reply");
        await serving;
    }
}
