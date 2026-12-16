using System.Collections.Concurrent;
using System.Data;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;

namespace NhatTanHRM.Services.Biometrics;

// Serializes all reads/checks/writes for one device across commands and SQL sessions.
// Native read-before-write alone cannot serialize two independent Worker instances.
public sealed class BiometricDeviceCommandLock : IAsyncDisposable
{
    private static readonly ConcurrentDictionary<int,SemaphoreSlim> gates=new();
    private readonly ApplicationDbContext db;
    private readonly SemaphoreSlim gate;
    private readonly string resource;
    private bool opened,locked;
    private bool disposed;
    private BiometricDeviceCommandLock(ApplicationDbContext db,int deviceId,SemaphoreSlim gate)
    {this.db=db;this.gate=gate;resource="Biometrics.DeviceCommand."+deviceId;}
    public static async Task<BiometricDeviceCommandLock> Acquire(ApplicationDbContext db,int deviceId,CancellationToken ct)
    {
        var gate=gates.GetOrAdd(deviceId,_=>new(1));await gate.WaitAsync(ct);
        var result=new BiometricDeviceCommandLock(db,deviceId,gate);
        try
        {
            if(db.Database.IsSqlServer())
            {
                if(db.Database.GetDbConnection().State!=ConnectionState.Open){await db.Database.OpenConnectionAsync(ct);result.opened=true;}
                var resource=result.resource;
                await db.Database.ExecuteSqlInterpolatedAsync($"DECLARE @r int; EXEC @r=sys.sp_getapplock @Resource={resource},@LockMode='Exclusive',@LockOwner='Session',@LockTimeout=15000; IF @r<0 THROW 51111,'Device command is busy.',1;",ct);
                result.locked=true;
            }
            return result;
        }
        catch{await result.DisposeAsync();throw;}
    }
    public async ValueTask DisposeAsync()
    {
        if(disposed)return;
        disposed=true;
        try
        {
            if(locked){locked=false;await db.Database.ExecuteSqlInterpolatedAsync($"EXEC sys.sp_releaseapplock @Resource={resource},@LockOwner='Session';",CancellationToken.None);}
        }
        finally
        {
            try{if(opened)await db.Database.CloseConnectionAsync();}
            finally{gate.Release();}
        }
    }
}
