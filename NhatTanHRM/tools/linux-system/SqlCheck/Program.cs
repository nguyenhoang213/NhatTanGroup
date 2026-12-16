using Microsoft.Data.SqlClient;
using NhatTanHRM.Services;
using System.Text.Json;

if (!OperatingSystem.IsLinux()) throw new PlatformNotSupportedException("Linux SQL connection check only.");
var connectionString = File.ReadAllText("/opt/quanlynhansu-test/system/connection-string").Trim();
DatabaseStartupStatus.RequireHrmDatabase(connectionString);
try
{
    await using var connection = new SqlConnection(connectionString);
    await connection.OpenAsync();
    await using var command = connection.CreateCommand();
    command.CommandText = """
        SELECT DB_NAME(), IS_SRVROLEMEMBER('sysadmin'), IS_ROLEMEMBER('db_owner'),
               IS_ROLEMEMBER('db_datareader'), IS_ROLEMEMBER('db_datawriter'),
               HAS_PERMS_BY_NAME(NULL,NULL,'ALTER ANY LOGIN'),
               HAS_PERMS_BY_NAME(DB_NAME(),'DATABASE','ALTER'),
               HAS_PERMS_BY_NAME(DB_NAME(),'DATABASE','CREATE TABLE'),
               (SELECT COUNT(*) FROM dbo.__EFMigrationsHistory)
        """;
    await using var reader = await command.ExecuteReaderAsync();
    if (!await reader.ReadAsync()) throw new InvalidOperationException("No SQL metadata returned.");
    var permissions = new {
        Database = reader.GetString(0), Sysadmin = reader.GetInt32(1), DbOwner = reader.GetInt32(2),
        Reader = reader.GetInt32(3), Writer = reader.GetInt32(4), AlterLogin = reader.GetInt32(5),
        AlterDatabase = reader.GetInt32(6), CreateTable = reader.GetInt32(7), MigrationHistoryCount = reader.GetInt32(8)
    };
    if (permissions.Database != "HRM_DB" || permissions.Sysadmin != 0 || permissions.DbOwner != 0 ||
        permissions.Reader != 1 || permissions.Writer != 1 || permissions.AlterLogin != 0 ||
        permissions.AlterDatabase != 0 || permissions.CreateTable != 0)
        throw new InvalidOperationException("Unexpected SQL trial permissions.");
    Console.WriteLine(JsonSerializer.Serialize(permissions));
    await reader.CloseAsync();
    var status = await DatabaseStartupStatus.CheckAsync(connectionString);
    Console.WriteLine(JsonSerializer.Serialize(new {status.Connected, status.Updated, status.PendingMigrations}));
    return status.Updated ? 0 : 1;
}
catch (Exception error)
{
    // Connection configuration and credential values must not enter console logs.
    Console.Error.WriteLine("SQL check failed: " + error.GetType().Name);
    if (error is SqlException sql) Console.Error.WriteLine("SQL error number: " + sql.Number);
    return 1;
}
