using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NhatTanHRM.ISUP.Worker;

namespace NhatTanHRM.Tests.Linux;

internal static class NativeAbiChecks
{
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate IntPtr Layout();
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int Invoke(IntPtr callback);
    private static CmsWorker? cms;
    private static IsupAlarmWorker? alarm;
    private static IsupOptions? config;
    private static Exception? callbackError;

    public static void Run(string path, Action<bool, string> check)
    {
        var library = NativeLibrary.Load(Path.GetFullPath(path));
        try
        {
            var layout = Marshal.GetDelegateForFunctionPointer<Layout>(NativeLibrary.GetExport(library, "abi_layout_json"));
            using var document = JsonDocument.Parse(Marshal.PtrToStringUTF8(layout())!);
            foreach (var item in document.RootElement.EnumerateObject())
            {
                var parts = item.Name.Split('.');
                var owner = typeof(CmsWorker).Assembly.GetType("NhatTanHRM.ISUP.Worker." + parts[0])!;
                var type = owner.GetNestedType(parts[1], BindingFlags.NonPublic)!;
                check(Marshal.SizeOf(type) == item.Value.GetProperty("NativeSize").GetInt32(), item.Name + " size matches compiled Linux header");
                foreach (var field in item.Value.EnumerateObject().Where(field => field.Name != "NativeSize"))
                    check(Marshal.OffsetOf(type, field.Name).ToInt64() == field.Value.GetInt64(), item.Name + "." + field.Name + " offset matches compiled Linux header");
            }
            config = new IsupOptions { LinuxSdkTrial = true, AdvertisedAddress = "192.0.2.1", AlarmTcpPort = 27661,
                AlarmUdpPort = 27661, AlarmServerType = 2 };
            var options = Options.Create(config);
            var alarms = new AttendanceAlarmQueue(options);
            alarm = new IsupAlarmWorker(options, alarms, NullLogger<IsupAlarmWorker>.Instance);
            cms = new CmsWorker(options, new DeviceSessionManager(), new IsupStateQueue(), alarm, null!,
                new EphemeralDataProtectionProvider(), NullLogger<CmsWorker>.Instance);
            var cmsCallback = Delegate.CreateDelegate(typeof(CmsWorker).GetNestedType("RegisterCallback", BindingFlags.NonPublic)!,
                typeof(NativeAbiChecks).GetMethod(nameof(OnCms), BindingFlags.Static | BindingFlags.NonPublic)!);
            var alarmCallback = Delegate.CreateDelegate(typeof(IsupAlarmWorker).GetNestedType("AlarmCallback", BindingFlags.NonPublic)!,
                typeof(NativeAbiChecks).GetMethod(nameof(OnAlarm), BindingFlags.Static | BindingFlags.NonPublic)!);
            var cmsInvoke = Marshal.GetDelegateForFunctionPointer<Invoke>(NativeLibrary.GetExport(library, "abi_call_cms"));
            var alarmInvoke = Marshal.GetDelegateForFunctionPointer<Invoke>(NativeLibrary.GetExport(library, "abi_call_alarm"));
            var cmsResult = cmsInvoke(Marshal.GetFunctionPointerForDelegate(cmsCallback));
            check(cmsResult == 1 && callbackError is null, "Native Linux thread calls real CMS registration handler and validates response; malformed lengths rejected (result " + cmsResult + ")");
            var alarmResult = alarmInvoke(Marshal.GetFunctionPointerForDelegate(alarmCallback));
            check(alarmResult == 1 && callbackError is null, "Native Linux thread calls real ISAPI Alarm handler (result " + alarmResult + ")");
            check(alarms.Events.Reader.TryRead(out var received) && received.Type == 13 && received.Serial == "ABI-SERIAL" &&
                received.Payload == "{\"eventType\":\"ABI_PROBE\"}", "Alarm native pointers deliver the exact payload to the managed queue");
            config.LinuxSdkTrial = false; config.LinuxDeviceTrial = true; config.LinuxDeviceAllowedDevices = ["MCCNH", "MCCTEST"];
            check(cmsInvoke(Marshal.GetFunctionPointerForDelegate(cmsCallback)) == -1, "Linux device callback rejects a Device ID outside the configured list");
            GC.KeepAlive(cmsCallback); GC.KeepAlive(alarmCallback);
        }
        finally { NativeLibrary.Free(library); cms = null; alarm = null; config = null; }
    }

    private static int OnCms(int user, uint type, IntPtr data, uint length, IntPtr output, uint outputLength, IntPtr context)
    {
        try
        {
            if (user != -123456 || context != new IntPtr(0x1234)) return 0;
            return (int)typeof(CmsWorker).GetMethod("OnRegister", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(cms, [user, type, data, length, output, outputLength, config])!;
        }
        catch (Exception error) { callbackError = error; return 0; }
    }
    private static int OnAlarm(int user, IntPtr data, IntPtr context)
    {
        try
        {
            if (user != -123456 || context != new IntPtr(0x1234)) return 0;
            return (int)typeof(IsupAlarmWorker).GetMethod("OnAlarm", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(alarm, [data])!;
        }
        catch (Exception error) { callbackError = error; return 0; }
    }
}
