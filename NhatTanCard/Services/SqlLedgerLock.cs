using Microsoft.EntityFrameworkCore;
using NhatTanCard.Data;

namespace NhatTanCard.Services;

public interface ILedgerLock
{
    Task Acquire();
}

public sealed class SqlLedgerLock(CardDb db) : ILedgerLock
{
    public async Task Acquire()
    {
        await db.Database.ExecuteSqlRawAsync("""
            DECLARE @result int;
            EXEC @result = sys.sp_getapplock @Resource = N'NhatTanCard.Ledger', @LockMode = 'Exclusive',
                @LockOwner = 'Transaction', @LockTimeout = 15000;
            IF @result < 0 THROW 51000, N'Kho đang bận. Vui lòng thử lại.', 1;
            """);
    }
}

