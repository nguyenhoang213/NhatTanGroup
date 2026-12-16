using System.Runtime.InteropServices;

namespace NhatTanHRM.ISUP.Worker;

public static class NativeSdkLoader
{
    public static IntPtr LoadCms(string sdkPath, bool linuxTrial = false)
        => Load(sdkPath, "HCISUPCMS.dll", "libHCISUPCMS.so", linuxTrial);

    public static IntPtr LoadAlarm(string sdkPath, bool linuxTrial = false)
        => Load(sdkPath, "HCISUPAlarm.dll", "libHCISUPAlarm.so", linuxTrial);

    private static IntPtr Load(string sdkPath, string windowsName, string linuxName, bool linuxTrial)
    {
        if (string.IsNullOrWhiteSpace(sdkPath)) throw new InvalidOperationException("Thiếu Isup:SdkPath.");
        var directory = Path.GetFullPath(sdkPath);
        var libraryName = OperatingSystem.IsWindows() ? windowsName : linuxName;
        var libraryPath = Path.Combine(directory, libraryName);
        if (!File.Exists(libraryPath)) throw new FileNotFoundException("Thiếu native ISUP CMS SDK", libraryPath);
        if (!OperatingSystem.IsWindows() && !(OperatingSystem.IsLinux() && linuxTrial))
            throw new PlatformNotSupportedException("Linux cần bật rõ chế độ thử hoặc Production sau khi kiểm ABI của SDK x64.");
        if (RuntimeInformation.ProcessArchitecture != Architecture.X64)
            throw new PlatformNotSupportedException("ISUP SDK hiện có chỉ được kiểm thử trên x64.");
        Directory.SetCurrentDirectory(directory);
        return NativeLibrary.Load(libraryPath);
    }
}
