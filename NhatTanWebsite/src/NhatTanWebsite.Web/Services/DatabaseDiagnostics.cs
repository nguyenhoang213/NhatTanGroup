using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NhatTanWebsite.Data;

namespace NhatTanWebsite.Services;

public static class DatabaseDiagnostics
{
    public static async Task<bool> WriteStatus(WebsiteDbContext db, TextWriter output)
    {
        // Validate before opening, including callers outside the web host.
        var connection = new SqlConnectionStringBuilder(WebsiteConnection.Validate(db.Database.GetConnectionString()));
        await output.WriteLineAsync("Database: WEBSITE_DB");
        await output.WriteLineAsync("Server: " + connection.DataSource);
        await output.WriteLineAsync("Authentication: " + (connection.IntegratedSecurity ? "Windows" : "SQL / token"));
        try
        {
            // Open directly so a restricted Windows EventLog provider cannot mask the SQL error.
            await db.Database.GetDbConnection().OpenAsync();
            await output.WriteLineAsync("Connected: True");
            var pending = (await db.Database.GetPendingMigrationsAsync()).ToArray();
            await output.WriteLineAsync("Pending migrations: " + (pending.Length == 0 ? "none" : string.Join(", ", pending)));
            return true;
        }
        catch (SqlException error)
        {
            await output.WriteLineAsync("Connected/status check: Failed");
            await output.WriteLineAsync($"SQL error {error.Number}: {error.Message}");
            return false;
        }
        finally
        {
            await db.Database.GetDbConnection().CloseAsync();
        }
    }
}
