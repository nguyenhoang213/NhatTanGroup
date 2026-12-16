using System.Reflection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NhatTanHRM.ISUP.Worker;

namespace NhatTanHRM.Tests.Biometric;

internal static class CmsDisconnectChecks
{
    public static void Run(Action<bool,string> check)
    {
        var sessions=new DeviceSessionManager();
        var states=new IsupStateQueue();
        var cms=new CmsWorker(Options.Create(new IsupOptions()),sessions,states,null!,null!,null!,NullLogger<CmsWorker>.Instance);
        var callback=typeof(CmsWorker).GetMethod("OnRegister",BindingFlags.Instance|BindingFlags.NonPublic)!;
        int Disconnect(int session)=>(int)callback.Invoke(cms,[session,1u,IntPtr.Zero,0u,IntPtr.Zero,0u,new IsupOptions()])!;
        sessions.Online("TARGET",88,null);sessions.Online("OTHER",89,null);
        check(Disconnect(88)==1&&!sessions.TryGetOnline("TARGET",out _)&&sessions.TryGetOnline("OTHER",out _)&&
            states.Events.Reader.TryRead(out var change)&&change.DeviceId=="TARGET"&&!change.Online,
            "A real CMS offline callback with no registration buffer invalidates only its SDK session and queues offline state");
        sessions.Online("TARGET",90,null);
        check(Disconnect(88)==1&&sessions.TryGetOnline("TARGET",out var current)&&current.UserId==90&&!states.Events.Reader.TryRead(out _),
            "A late offline callback for an old SDK session preserves the reconnected terminal");
        sessions.Online("AMBIGUOUS-A",91,null);sessions.Online("AMBIGUOUS-B",91,null);
        check(Disconnect(91)==1&&sessions.TryGetOnline("AMBIGUOUS-A",out _)&&sessions.TryGetOnline("AMBIGUOUS-B",out _)&&
            !states.Events.Reader.TryRead(out _),"Ambiguous SDK session IDs never mark an arbitrary terminal offline");
    }
}
