using Microsoft.EntityFrameworkCore;
using NhatTanWebsite.Data;
using NhatTanWebsite.Services;

namespace NhatTanWebsite.Tests.Database;

internal static class DatabaseGuardTests
{
    public static async Task Run(Action<bool, string> check, Action<Action, string> reject)
    {
        reject(() => LocalWebsiteDatabase.Validate("Server=remote.example;Database=WEBSITE_DB;Integrated Security=True"),
            "Local acceptance rejects remote WEBSITE_DB before connection");
        reject(() => LocalWebsiteDatabase.Validate("Server=localhost;Database=HRM_DB;Integrated Security=True"),
            "Local acceptance rejects non-website database before connection");
        check(LocalWebsiteDatabase.Validate("Server=localhost;Database=WEBSITE_DB;Integrated Security=True").Contains("WEBSITE_DB"),
            "Local acceptance permits local WEBSITE_DB");
        reject(() => WebsiteConnection.Validate("Server=localhost;Database=WEBSITE_DB;AttachDbFilename=C:\\test.mdf"),
            "Reject attached database files even with WEBSITE_DB catalog");
        reject(() => WebsiteConnection.Validate("Server=localhost;Database=WEBSITE_DB;User Instance=True"),
            "Reject SQL UserInstance");
        await using var db = new WebsiteDbContext(new DbContextOptionsBuilder<WebsiteDbContext>()
            .UseSqlServer("Server=localhost;Database=HRM_DB;Integrated Security=True").Options);
        using var output = new StringWriter();
        try
        {
            await DatabaseDiagnostics.WriteStatus(db, output);
            check(false, "Diagnostics reject non-website database before connection");
        }
        catch (InvalidOperationException error) when (error.Message.Contains("chỉ được kết nối WEBSITE_DB"))
        {
            check(true, "Diagnostics reject non-website database before connection");
        }
        check(output.ToString().Length == 0 && db.Database.GetDbConnection().State == System.Data.ConnectionState.Closed,
            "Rejected diagnostic opens no connection and outputs no configuration");
    }
}
