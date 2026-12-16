using System.Data;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;

namespace NhatTanHRM.Services;

// Shared by manual creation and device imports; keep the lock until the employee is saved.
public sealed class EmployeeCodeAllocationLock : IAsyncDisposable
{
    private static readonly SemaphoreSlim gate=new(1);
    private readonly ApplicationDbContext db;
    private bool opened,locked;
    private EmployeeCodeAllocationLock(ApplicationDbContext db)=>this.db=db;
    public static async Task<EmployeeCodeAllocationLock> Acquire(ApplicationDbContext db,CancellationToken ct=default)
    {
        await gate.WaitAsync(ct);var result=new EmployeeCodeAllocationLock(db);
        try
        {
            if(db.Database.IsSqlServer())
            {
                if(db.Database.GetDbConnection().State!=ConnectionState.Open){await db.Database.OpenConnectionAsync(ct);result.opened=true;}
                await db.Database.ExecuteSqlRawAsync("DECLARE @r int; EXEC @r=sys.sp_getapplock @Resource='Employees.CodeAllocation',@LockMode='Exclusive',@LockOwner='Session',@LockTimeout=15000; IF @r<0 THROW 51112,'Employee code allocation is busy.',1;",ct);
                result.locked=true;
            }
            return result;
        }
        catch{await result.DisposeAsync();throw;}
    }
    public async ValueTask DisposeAsync()
    {
        try{if(locked)await db.Database.ExecuteSqlRawAsync("EXEC sys.sp_releaseapplock @Resource='Employees.CodeAllocation',@LockOwner='Session';",CancellationToken.None);}
        finally{try{if(opened)await db.Database.CloseConnectionAsync();}finally{gate.Release();}}
    }
}
