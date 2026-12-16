using System.Reflection;
using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NhatTanHRM.Data;
using NhatTanHRM.ISUP.Worker;
using NhatTanHRM.Models;
using NhatTanHRM.Services;

namespace NhatTanHRM.Tests.Linux;

internal static class LinuxDeviceTrialChecks
{
    public static async Task RunAsync(Action<bool, string> check)
    {
        var config = new IsupOptions { LinuxDeviceTrial = true, ListenAddress = "172.26.43.235", AdvertisedAddress = "192.168.1.184",
            CmsPort = 17660, AlarmTcpPort = 17661, AlarmUdpPort = 17661, LinuxDeviceAllowedDevices = ["MCCNH", "MCCTEST"] };
        check(config.IsValidLinuxDeviceTrial(true, true), "Linux device trial accepts private IPv4 and explicit device scope");
        check(!config.IsValidLinuxDeviceTrial(true, false) && !config.IsValidLinuxDeviceTrial(false, true), "Linux device trial cannot run in Production or on Windows");
        config.ListenAddress = "0.0.0.0"; check(!config.IsValidLinuxDeviceTrial(true, true), "Linux device trial rejects all-interface listeners");
        config.ListenAddress = "172.26.43.235"; config.AdvertisedAddress = "203.0.113.1";
        check(!config.IsValidLinuxDeviceTrial(true, true), "Linux device trial rejects public advertised addresses");
        config.AdvertisedAddress = "192.168.1.184"; config.BiometricsEnabled = true;
        check(!config.IsValidLinuxDeviceTrial(true, true), "Linux device trial does not enable biometric commands"); config.BiometricsEnabled = false;
        config.LinuxBiometricTrial=true;
        check(!config.IsValidLinuxBiometricTrial(true,true),"Linux biometric trial requires enabled biometric commands");
        config.BiometricsEnabled=true;
        check(config.IsValidLinuxBiometricTrial(true,true)&&config.IsValidLinuxDeviceTrial(true,true),"Explicit Linux biometric trial accepts the existing restricted device configuration");
        check(!config.IsValidLinuxBiometricTrial(false,true)&&!config.IsValidLinuxBiometricTrial(true,false),"Linux biometric trial cannot enable commands in Windows or Production");
        config.LinuxBiometricTrial=false;config.BiometricsEnabled=false;
        config.LinuxDeviceAllowedDevices = [];
        check(!config.IsValidLinuxDeviceTrial(true, true), "Linux device trial requires an explicit nonempty device list"); config.LinuxDeviceAllowedDevices = ["MCCNH", "MCCTEST"];
        var memory = "linux-device-key-" + Guid.NewGuid();
        var services = new ServiceCollection();
        services.AddHttpContextAccessor();
        services.AddDbContext<ApplicationDbContext>(options => options.UseInMemoryDatabase(memory));
        using var provider = services.BuildServiceProvider();
        var originalProvider = new EphemeralDataProtectionProvider();
        var linuxProvider = new EphemeralDataProtectionProvider();
        var ciphertext = originalProvider.CreateProtector(IsupSecretProtection.Purpose).Protect("ABI-test-key-not-a-real-secret");
        using (var scope = provider.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.AttendanceDevices.Add(new() { Id = 1, Code = "ABI1", Name = "ABI test", IsupDeviceId = "MCCTEST", IsActive = true, IsupKeyCiphertext = ciphertext });
            await db.SaveChangesAsync();
        }
        config.Devices["MCCTEST"] = "ABI-test-key-not-a-real-secret";
        config.LinuxDeviceKeySources["MCCTEST"] = ciphertext;
        var options = Options.Create(config);
        var queue = new AttendanceAlarmQueue(options);
        var alarm = new IsupAlarmWorker(options, queue, NullLogger<IsupAlarmWorker>.Instance);
        var cms = new CmsWorker(options, new DeviceSessionManager(), new IsupStateQueue(), alarm,
            provider.GetRequiredService<IServiceScopeFactory>(), linuxProvider, NullLogger<CmsWorker>.Instance);
        var getKey = typeof(CmsWorker).GetMethod("GetDeviceKey", BindingFlags.Instance | BindingFlags.NonPublic)!;
        string? Key() => (string?)getKey.Invoke(cms, ["MCCTEST", config]);
        check(Key() == config.Devices["MCCTEST"], "Selected Linux device can use a privately transferred Windows-protected key");
        config.LinuxDeviceKeySources["MCCTEST"] = "different-source";
        var rejected = false;
        try { Key(); } catch (TargetInvocationException error) when (error.InnerException is CryptographicException) { rejected = true; }
        check(rejected, "Changed database ciphertext never falls back to a stale transferred key");
        config.LinuxDeviceKeySources["MCCTEST"] = ciphertext; config.LinuxDeviceTrial = false;
        rejected = false;
        try { Key(); } catch (TargetInvocationException error) when (error.InnerException is CryptographicException) { rejected = true; }
        check(rejected, "Windows and ordinary worker key behavior never use the Linux-only fallback"); config.LinuxDeviceTrial = true;
        using (var scope = provider.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var device = await db.AttendanceDevices.SingleAsync();
            check(device.IsupKeyCiphertext == ciphertext, "Linux key fallback preserves the original database ciphertext");
            device.IsActive = false; await db.SaveChangesAsync();
        }
        check(Key() is null, "A disabled device cannot use a transferred Linux key");
        var persistence = new AttendancePersistenceService(provider.GetRequiredService<IServiceScopeFactory>(), new DeviceSessionManager(),
            NullLogger<AttendancePersistenceService>.Instance, options);
        var ignored = await persistence.SaveOneAsync(new(13, "", "{\"deviceID\":\"UNLISTED\",\"employeeNoString\":\"42\",\"time\":\"2026-12-01T08:30:00+07:00\"}", DateTimeOffset.UtcNow), default);
        check(ignored.Status == AttendancePersistenceStatus.Ignored, "Linux persistence rejects attendance outside the explicit device list");
        using(var scope=provider.CreateScope())
        {
            var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var selected=await db.AttendanceDevices.SingleAsync();selected.IsActive=true;
            db.AttendanceDevices.AddRange(new(){Id=2,Code="OUT",Name="Outside scope",IsupDeviceId="UNLISTED"},
                new(){Id=3,Code="OFF",Name="Disabled",IsupDeviceId="MCCNH",IsActive=false});
            db.BiometricOperations.AddRange(new(){DeviceId=1,State="Queued"},new(){DeviceId=2,State="Queued"},new(){DeviceId=3,State="Queued"});
            await db.SaveChangesAsync();
            var command=new BiometricCommandWorker(options,provider.GetRequiredService<IServiceScopeFactory>(),linuxProvider,new BiometricDeviceTransport(cms,new DeviceSessionManager()));
            var restrict=typeof(BiometricCommandWorker).GetMethod("LinuxScope",BindingFlags.Instance|BindingFlags.NonPublic)!;
            var query=(IQueryable<BiometricOperation>)restrict.Invoke(command,[db.BiometricOperations,db])!;
            check(await query.CountAsync()==1&&await query.AllAsync(x=>x.DeviceId==1),"Linux biometric command queue excludes unlisted and disabled devices");
            config.LinuxDeviceTrial=false;
            query=(IQueryable<BiometricOperation>)restrict.Invoke(command,[db.BiometricOperations,db])!;
            check(await query.CountAsync()==3,"Ordinary Windows biometric command scope is unchanged");
            config.LinuxDeviceTrial=true;
        }
    }
}
