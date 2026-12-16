using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NhatTanMail.Data;
using NhatTanMail.Services;
using Xunit;

namespace NhatTanMail.Tests;

public sealed class SqlServerVerificationTests
{
    [LocalSqlFact]
    public async Task BackupRestoresApplicationDataToAFreshDatabase()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var ct = timeout.Token;
        var source = "NhatTanMail_Verification_" + Guid.NewGuid().ToString("N");
        var target = "NhatTanMail_Restore_" + Guid.NewGuid().ToString("N");
        var folder = Directory.CreateTempSubdirectory("nhattan-sql-");
        var backup = Path.Combine(folder.FullName, "mail.bak");
        var master = new SqlConnectionStringBuilder
        {
            DataSource = @"(localdb)\MSSQLLocalDB",
            InitialCatalog = "master",
            IntegratedSecurity = true,
            TrustServerCertificate = true,
            ConnectTimeout = 5,
            Pooling = false
        };
        await using var connection = new SqlConnection(master.ConnectionString);
        await using var original = Context(source);
        await using var restored = Context(target);

        try
        {
            await original.Database.MigrateAsync(ct);
            original.Settings.Add(new MailSetting { OwnerId = "verification-user", Kind = "preference", Key = "language", Value = "en" });
            await original.SaveChangesAsync(ct);

            await connection.OpenAsync(ct);
            var names = new Dictionary<int, string>();
            await using (var files = connection.CreateCommand())
            {
                files.CommandText = "SELECT type, name FROM sys.master_files WHERE database_id = DB_ID(@database);";
                files.Parameters.AddWithValue("@database", source);
                await using var rows = await files.ExecuteReaderAsync(ct);
                while (await rows.ReadAsync(ct))
                    names.Add(rows.GetByte(0), rows.GetString(1));
            }

            await ExecuteAsync($"BACKUP DATABASE [{source}] TO DISK = @backup WITH COPY_ONLY, CHECKSUM;");
            await ExecuteAsync("RESTORE VERIFYONLY FROM DISK = @backup WITH CHECKSUM;");
            var dataFile = SqlLiteral(Path.Combine(folder.FullName, "restored.mdf"));
            var logFile = SqlLiteral(Path.Combine(folder.FullName, "restored.ldf"));
            await ExecuteAsync($"""
                RESTORE DATABASE [{target}] FROM DISK = @backup WITH CHECKSUM,
                    MOVE {SqlLiteral(names[0])} TO {dataFile}, MOVE {SqlLiteral(names[1])} TO {logFile};
                """);

            Assert.Empty(await restored.Database.GetPendingMigrationsAsync(ct));
            Assert.Equal("en", await restored.Settings.Where(x => x.Key == "language").Select(x => x.Value).SingleAsync(ct));
        }
        finally
        {
            using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(20));
            await restored.Database.EnsureDeletedAsync(cleanup.Token);
            await original.Database.EnsureDeletedAsync(cleanup.Token);
            File.Delete(backup);
            folder.Delete();
        }

        MailDb Context(string database)
        {
            var settings = new SqlConnectionStringBuilder(master.ConnectionString) { InitialCatalog = database };
            return new MailDb(new DbContextOptionsBuilder<MailDb>().UseSqlServer(settings.ConnectionString).Options);
        }

        async Task ExecuteAsync(string sql)
        {
            await using var command = connection.CreateCommand();
            command.CommandText = sql;
            command.Parameters.AddWithValue("@backup", backup);
            await command.ExecuteNonQueryAsync(ct);
        }
    }

    private static string SqlLiteral(string value) => "N'" + value.Replace("'", "''", StringComparison.Ordinal) + "'";

    [LocalSqlFact]
    public async Task MigrationAndCompetingWorkersPreserveOneAmbiguousDelivery()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(45));
        var ct = timeout.Token;
        var name = "NhatTanMail_Verification_" + Guid.NewGuid().ToString("N");
        var connection = new SqlConnectionStringBuilder
        {
            DataSource = "localhost",
            InitialCatalog = name,
            IntegratedSecurity = true,
            TrustServerCertificate = true,
            ConnectTimeout = 5,
            Pooling = false
        };
        var transport = new AmbiguousTransport();
        var options = new MailOptions { Mode = "Production" };
        var services = new ServiceCollection();
        services.AddDbContext<MailDb>(db => db.UseSqlServer(connection.ConnectionString));
        services.AddSingleton<IMailDelivery>(transport);
        await using var provider = services.BuildServiceProvider();
        var id = Guid.NewGuid();
        var interrupted = Guid.NewGuid();

        try
        {
            await using (var scope = provider.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<MailDb>();
                await db.Database.MigrateAsync(ct);
                await db.Database.MigrateAsync(ct);
                Assert.Empty(await db.Database.GetPendingMigrationsAsync(ct));

                var mail = new StoredMail { Id = id, OwnerId = "verification-user", Folder = "outbox", Subject = "SQL verification" };
                mail.Files.Add(new MailFile { Name = "sample.txt", Bytes = [1, 2, 3] });
                db.Mail.Add(mail);
                db.Users.Add(new MailUser { Id = mail.OwnerId, Email = "verification@example.invalid" });
                db.Deliveries.Add(new Delivery { Id = id, DraftId = mail.Id, OwnerId = mail.OwnerId, Due = DateTimeOffset.UtcNow.AddMinutes(-1) });
                db.Deliveries.Add(new Delivery { Id = interrupted, DraftId = interrupted, OwnerId = mail.OwnerId,
                    Due = DateTimeOffset.UtcNow.AddHours(-1), Updated = DateTimeOffset.UtcNow.AddHours(-1), Status = "Sending" });
                await db.SaveChangesAsync(ct);
            }

            using (var first = Worker())
            using (var second = Worker())
            {
                await Task.WhenAll(first.StartAsync(ct), second.StartAsync(ct));
                try
                {
                    while (await StatusAsync(id) != "Unknown" || await StatusAsync(interrupted) != "Unknown")
                        await Task.Delay(150, ct);

                    // Give both workers one more tick after the ambiguous SMTP response.
                    await Task.Delay(TimeSpan.FromMilliseconds(2200), ct);
                    Assert.Equal(1, transport.Calls);
                    Assert.Equal("Unknown", await StatusAsync(id));
                    Assert.Equal("Unknown", await StatusAsync(interrupted));

                    await using var scope = provider.CreateAsyncScope();
                    var db = scope.ServiceProvider.GetRequiredService<MailDb>();
                    var retained = await db.Mail.Include(x => x.Files).AsNoTracking().SingleAsync(x => x.Id == id, ct);
                    Assert.Equal("outbox", retained.Folder);
                    Assert.Equal("sample.txt", Assert.Single(retained.Files).Name);
                }
                finally
                {
                    using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                    await Task.WhenAll(first.StopAsync(stop.Token), second.StopAsync(stop.Token));
                }
            }
        }
        finally
        {
            await using var scope = provider.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<MailDb>();
            using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            await db.Database.EnsureDeletedAsync(cleanup.Token);
        }

        DeliveryWorker Worker() => new(provider.GetRequiredService<IServiceScopeFactory>(), options, NullLogger<DeliveryWorker>.Instance);

        async Task<string> StatusAsync(Guid deliveryId)
        {
            await using var scope = provider.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<MailDb>().Deliveries
                .Where(x => x.Id == deliveryId).Select(x => x.Status).SingleAsync(ct);
        }
    }

    private sealed class AmbiguousTransport : IMailDelivery
    {
        private int calls;
        public int Calls => Volatile.Read(ref calls);

        public Task<string?> SendAsync(MailUser user, StoredMail mail, CancellationToken ct)
        {
            Interlocked.Increment(ref calls);
            throw new IOException("Simulated disconnect after submission began.");
        }
    }

    private sealed class LocalSqlFactAttribute : FactAttribute
    {
        public LocalSqlFactAttribute()
        {
            if (Environment.GetEnvironmentVariable("NHATTAN_VERIFY_LOCAL_SQL") != "1")
                Skip = "Set NHATTAN_VERIFY_LOCAL_SQL=1 to run against an isolated database on localhost.";
        }
    }
}
