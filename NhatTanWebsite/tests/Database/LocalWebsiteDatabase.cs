using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using NhatTanWebsite.Data;

namespace NhatTanWebsite.Tests.Database;

internal static class LocalWebsiteDatabase
{
    public static string ReadConnection()
    {
        var config = new ConfigurationBuilder().SetBasePath(NhatTanWebsite.Tests.TestPaths.WebRoot)
            .AddJsonFile("appsettings.json").AddJsonFile("appsettings.Development.json", optional: true)
            .AddUserSecrets(typeof(WebsiteDbContext).Assembly, optional: true).AddEnvironmentVariables().Build();
        return Validate(config.GetConnectionString("Website"));
    }

    public static string Validate(string? value)
    {
        var connection = WebsiteConnection.Validate(value);
        var server = new SqlConnectionStringBuilder(connection).DataSource;
        if (!new[] { "localhost", ".", "(local)", "127.0.0.1", "tcp:127.0.0.1,1433", "tcp:localhost,1433", Environment.MachineName }
            .Contains(server, StringComparer.OrdinalIgnoreCase))
            throw new InvalidOperationException("Acceptance is restricted to local WEBSITE_DB.");
        return connection;
    }
}
