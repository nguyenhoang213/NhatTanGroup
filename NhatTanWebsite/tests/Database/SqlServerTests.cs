using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using NhatTanWebsite.Data;
using NhatTanWebsite.Domain;
using NhatTanWebsite.Services;

namespace NhatTanWebsite.Tests.Database;

internal static class SqlServerTests
{
    public static async Task Run()
    {
        var connection = LocalWebsiteDatabase.ReadConnection();

        using var memory = new MemoryCache(new MemoryCacheOptions());
        var cache = new PublicContentCache(memory);
        var options = new DbContextOptionsBuilder<WebsiteDbContext>().UseSqlServer(connection).Options;
        WebsiteDbContext Context() => new(options, cache);
        await using var db = Context();
        if (!await DatabaseDiagnostics.WriteStatus(db, Console.Out))
            throw new InvalidOperationException("SQL acceptance blocked by connection failure; no fixture data written.");
        if ((await db.Database.GetPendingMigrationsAsync()).Any())
            throw new InvalidOperationException("Apply migrations using the explicit EF CLI command before running SQL acceptance.");
        if (db.Database.HasPendingModelChanges()) throw new InvalidOperationException("Model differs from migrations.");

        var count = 0;
        void Check(bool result, string name)
        {
            if (!result) throw new InvalidOperationException("FAIL: " + name);
            Console.WriteLine("PASS: " + name);
            count++;
        }
        var run = "sql-acceptance-" + Guid.NewGuid().ToString("N");
        var item = new ContentItem { Module = "pages", Language = "vi", Slug = run, DraftSlug = run };
        var otherId = Guid.NewGuid();
        var redirect = "/" + run;
        try
        {
            db.Contents.Add(item);
            var service = new ContentService(db, cache);
            await service.Save(item, new() { Title = run }, 0, run);
            await using (var reopened = Context())
                Check(ContentDocument.Parse((await reopened.Contents.SingleAsync(x => x.Id == item.Id)).DraftJson).Title == run,
                    "Committed draft persists through a new context and connection");
            await service.Publish(item, item.Version, null, run);
            Check((await service.Public("pages", "vi")).Any(x => x.Item.Id == item.Id), "SQL publication is visible");

            await using (var first = Context())
            await using (var second = Context())
            {
                var a = await first.Contents.SingleAsync(x => x.Id == item.Id);
                var b = await second.Contents.SingleAsync(x => x.Id == item.Id);
                await new ContentService(first, cache).Save(a, new() { Title = run + " winner" }, a.Version, run);
                try
                {
                    await new ContentService(second, cache).Save(b, new() { Title = run + " stale" }, b.Version, run);
                    Check(false, "Database rejects concurrent stale write");
                }
                catch (DbUpdateConcurrencyException) { Check(true, "Database rejects concurrent stale write"); }
            }
            await using (var verify = Context())
            {
                Check(!await verify.Revisions.AnyAsync(x => x.ContentItemId == item.Id && x.Json.Contains("stale")),
                    "Failed concurrent write rolls back revision");
            }

            async Task Constraint(Action<WebsiteDbContext> change, string name)
            {
                await using var attempt = Context();
                change(attempt);
                try { await attempt.SaveChangesAsync(); Check(false, name); }
                catch (DbUpdateException error) when (error.InnerException is SqlException sql && sql.Number is 2601 or 2627 or 547)
                { Check(true, name); }
            }
            await Constraint(x => x.Contents.Add(new() { Id = otherId, Module = "pages", Slug = run, DraftSlug = run + "-other" }),
                "SQL rejects duplicate public slug");
            await Constraint(x => x.Contents.Add(new() { Id = otherId, Module = "pages", Slug = run + "-other", DraftSlug = run }),
                "SQL rejects duplicate draft slug");
            await Constraint(x => x.Contents.Add(new() { Id = otherId, Module = "news", Slug = run, DraftSlug = run, TranslationKey = item.TranslationKey }),
                "SQL rejects duplicate translation and language");
            await Constraint(x => x.Revisions.Add(new() { ContentItemId = otherId, Actor = run }),
                "SQL rejects orphan revision");
            await Constraint(x => x.Contents.Remove(x.Contents.Single(row => row.Id == item.Id)),
                "SQL protects content with revision history");

            await using (var transactionDb = Context())
            {
                await using var transaction = await transactionDb.Database.BeginTransactionAsync();
                transactionDb.Redirects.Add(new() { Source = redirect, Destination = "/vi" });
                await transactionDb.SaveChangesAsync();
                await transaction.RollbackAsync();
            }
            await using (var verify = Context())
                Check(!await verify.Redirects.AnyAsync(x => x.Source == redirect), "Explicit SQL transaction rolls back changes");

            await db.Entry(item).ReloadAsync();
            await service.Save(item, new() { Title = run + " restored" }, item.Version, run);
            Check((await service.Public("pages", "vi")).Single(x => x.Item.Id == item.Id).Document.Title == run,
                "SQL draft updates preserve published snapshot");
            await service.Publish(item, item.Version, DateTimeOffset.UtcNow.AddHours(1), run);
            await using (var verify = Context())
            {
                var persisted = await verify.Contents.SingleAsync(x => x.Id == item.Id);
                Check(persisted.ScheduledJson != null && persisted.PublishedJson != persisted.ScheduledJson,
                    "SQL persists independent scheduled snapshot");
            }
        }
        finally
        {
            // Delete only this run's fixtures, atomically, even when an assertion fails.
            await using var cleanup = Context();
            await using var transaction = await cleanup.Database.BeginTransactionAsync();
            await cleanup.Revisions.Where(x => x.ContentItemId == item.Id || x.ContentItemId == otherId || x.Actor == run).ExecuteDeleteAsync();
            await cleanup.Contents.Where(x => x.Id == item.Id || x.Id == otherId).ExecuteDeleteAsync();
            await cleanup.Activity.Where(x => x.Actor == run).ExecuteDeleteAsync();
            await cleanup.Redirects.Where(x => x.Source == redirect).ExecuteDeleteAsync();
            await transaction.CommitAsync();
        }
        await using var clean = Context();
        Check(!await clean.Contents.AnyAsync(x => x.Id == item.Id || x.Id == otherId)
            && !await clean.Revisions.AnyAsync(x => x.Actor == run)
            && !await clean.Activity.AnyAsync(x => x.Actor == run), "Acceptance fixtures cleaned up");
        Console.WriteLine($"Completed {count} SQL Server checks against local WEBSITE_DB.");
    }
}
