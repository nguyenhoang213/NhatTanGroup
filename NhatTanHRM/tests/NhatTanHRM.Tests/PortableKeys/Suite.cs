using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;

namespace NhatTanHRM.Tests.PortableKeys;

internal static class Suite
{
    public static async Task RunAsync(string[] args)
    {

if(!OperatingSystem.IsWindows()||args.Length!=1||Directory.Exists(args[0]))throw new ArgumentException("New synthetic fixture directory required.");
var services=new ServiceCollection();services.AddLogging();
services.AddDataProtection().SetApplicationName("QuanLyNhanSu.ISUP").PersistKeysToFileSystem(new DirectoryInfo(args[0])).ProtectKeysWithDpapi();
using var provider=services.BuildServiceProvider();
_ = provider.GetRequiredService<IDataProtectionProvider>().CreateProtector("fixture-only").Protect("synthetic-no-business-data");
Console.WriteLine("Synthetic Windows DPAPI ring created. No application keys or SQL accessed.");

    }
}

