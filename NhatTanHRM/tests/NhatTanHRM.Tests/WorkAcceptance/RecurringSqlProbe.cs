using NhatTanHRM.Tests.Shared;
using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace NhatTanHRM.Tests.WorkAcceptance;

internal sealed class RecurringSqlProbe : DbCommandInterceptor
{
    public int Reads;
    public int? FailSchedule;
    public bool PersistedBeforeFailure;
    public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,CommandEventData data,InterceptionResult<DbDataReader> result,CancellationToken ct=default)
    {
        Interlocked.Increment(ref Reads);
        if(FailSchedule.HasValue && command.CommandText.Contains("INSERT INTO [WorkRecurringOccurrences]",StringComparison.Ordinal)){
            IntegrationDatabase.RequireExistingIsolatedDatabase(command.Connection!.Database);
            await using var probe=command.Connection.CreateCommand();probe.Transaction=command.Transaction;
            probe.CommandText="SELECT COUNT(*) FROM WorkTasks WHERE RecurringScheduleId="+FailSchedule.Value;
            PersistedBeforeFailure=Convert.ToInt32(await probe.ExecuteScalarAsync(ct))>0;
            FailSchedule=null;throw new InvalidOperationException("Expected recurring rollback probe");
        }
        return result;
    }
}
