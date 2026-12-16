using NhatTanHRM.Tests.Shared;
using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace NhatTanHRM.Tests.WorkAcceptance;

// Inject a SQL failure only after Create has saved the child, at the parent conversion audit.
// Registered only by this isolated SQL test host; never part of the application runtime.
internal sealed class ConversionFailureProbe : DbCommandInterceptor
{
    public bool Enabled { get; set; }
    public bool Executed { get; private set; }
    public string ExpectedChildCode { get; set; } = "";
    public bool ChildWasPersisted { get; private set; }
    public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        if (Enabled && command.CommandText.Contains("WorkTaskHistories", StringComparison.Ordinal)
            && command.Parameters.Cast<DbParameter>().Any(p => p.Value is string value && value == "ChecklistConverted"))
        {
            IntegrationDatabase.RequireExistingIsolatedDatabase(command.Connection!.Database);
            await using var probe=command.Connection.CreateCommand();
            probe.Transaction=command.Transaction;
            probe.CommandText="SELECT COUNT(*) FROM dbo.WorkTasks WHERE Code=@code";
            var parameter=probe.CreateParameter();parameter.ParameterName="@code";parameter.Value=ExpectedChildCode;probe.Parameters.Add(parameter);
            ChildWasPersisted=Convert.ToInt32(await probe.ExecuteScalarAsync(cancellationToken))==1;
            Executed = true;
            command.CommandText = "THROW 51991,N'Expected isolated SQL rollback probe',1;\n" + command.CommandText;
        }
        return await base.ReaderExecutingAsync(command,eventData,result,cancellationToken);
    }
}
