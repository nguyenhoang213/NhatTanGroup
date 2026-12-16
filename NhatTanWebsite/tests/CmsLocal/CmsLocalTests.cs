using System.Diagnostics;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NhatTanWebsite.Data;
using NhatTanWebsite.Domain;
using NhatTanWebsite.Services;
using NhatTanWebsite.Tests.Database;

namespace NhatTanWebsite.Tests.CmsLocal;

internal static class CmsLocalTests
{
    public static async Task Run(bool visual = false)
    {
        var root = NhatTanWebsite.Tests.TestPaths.WorkspaceRoot;
        var script = visual ? Path.Combine(root,"tests","VisualBuilder","sql_browser_acceptance.py") : Path.Combine(root, "tests", "CmsLocal", "browser_acceptance.py");
        if (!File.Exists(script) || !File.Exists(NhatTanWebsite.Tests.TestPaths.WebAssembly))
            throw new InvalidOperationException("Run from the website directory after building Release.");
        var connection = LocalWebsiteDatabase.ReadConnection();
        await RunBrowser(script, root, null);
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<WebsiteDbContext>(options => options.UseSqlServer(connection));
        services.AddIdentityCore<WebsiteUser>(options => options.Password.RequiredLength = 8)
            .AddRoles<IdentityRole>().AddEntityFrameworkStores<WebsiteDbContext>();
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WebsiteDbContext>();
        if (!await DatabaseDiagnostics.WriteStatus(db, Console.Out))
            throw new InvalidOperationException("Connection failed; no fixture data written.");
        if ((await db.Database.GetPendingMigrationsAsync()).Any() || db.Database.HasPendingModelChanges())
            throw new InvalidOperationException("Migrations must match before CMS acceptance; no fixture data written.");

        var run = "cms-local-" + Guid.NewGuid().ToString("N");
        var translation = Guid.NewGuid();
        var email = run + "@example.invalid";
        var password = "Cms!9aA" + Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
        var manager = scope.ServiceProvider.GetRequiredService<UserManager<WebsiteUser>>();
        var user = new WebsiteUser { UserName = run, Email = email, EmailConfirmed = true };
        var count = 0;
        void Check(bool condition, string name)
        {
            if (!condition) throw new InvalidOperationException("FAIL: " + name);
            count++;
            Console.WriteLine("PASS: " + name);
        }
        void IdentityCheck(IdentityResult result)
        {
            if (!result.Succeeded) throw new InvalidOperationException(string.Join("; ", result.Errors.Select(x => x.Code)));
        }
        try
        {
            // Explicit, temporary CLI fixture. Never runs Initializer, migrations, or startup seeding.
            IdentityCheck(await manager.CreateAsync(user, password));
            IdentityCheck(await manager.AddClaimsAsync(user, new[] { "view", "create", "edit", "publish", "delete" }
                .Select(operation => new Claim("permission", "pages." + operation))));
            await RunBrowser(script, root, new Dictionary<string, string>
            {
                ["CMS_LOCAL_RUN"] = run,
                ["CMS_LOCAL_TRANSLATION"] = translation.ToString(),
                ["CMS_LOCAL_EMAIL"] = email,
                ["CMS_LOCAL_USERNAME"] = run,
                ["CMS_LOCAL_PASSWORD"] = password,
                ["ConnectionStrings__Website"] = connection
            });
            db.ChangeTracker.Clear();
            var item = await db.Contents.AsNoTracking().SingleAsync(x => x.TranslationKey == translation);
            Check(ContentDocument.Parse(item.DraftJson).Title == run + " draft-v3", "SQL retains final browser draft after web restart");
            Check(item.PublishedJson != null && ContentDocument.Parse(item.PublishedJson).Title == run + " published-v1",
                "SQL retains independent public snapshot after web restart");
            Check(item.ScheduledJson != null && ContentDocument.Parse(item.ScheduledJson).Title == run + " scheduled-v2"
                && item.PublishAt > DateTimeOffset.UtcNow, "SQL retains scheduled snapshot independently of later draft");
            Check(item.Slug == run && item.DraftSlug == run + "-draft" && item.ScheduledSlug == run + "-scheduled",
                "SQL retains independent published, scheduled and draft URLs");
            if(visual)
            {
                var design=ContentDocument.Parse(item.DraftJson).VisualPage;
                Check(design!=null&&design.Html.Contains("Section B")&&design.Html.IndexOf("Section B",StringComparison.Ordinal)<design.Html.IndexOf("Section A",StringComparison.Ordinal),"SQL retains nested visual component order");
                Check(design!=null&&design.ProjectJson.Contains("Section A")&&design.Css.Contains("padding")
                    &&ContentDocument.Parse(item.PublishedJson!).VisualPage?.Html.Contains("published-v1")==true
                    &&ContentDocument.Parse(item.ScheduledJson!).VisualPage?.Html.Contains("scheduled-v2")==true,"SQL retains complete GrapesJS project, CSS and independent rendered snapshots");
            }
            else Check(ContentDocument.Parse(item.DraftJson).Sections.Select(x => x.Title).SequenceEqual(new[] { "Section B", "Section A" }),
                "SQL retains section builder order");
            Check(await db.Revisions.CountAsync(x => x.ContentItemId == item.Id && x.Actor == run) >= 3
                && await db.Activity.CountAsync(x => x.Actor == run && x.Target == item.Id.ToString()) >= 5,
                "Browser mutations retain revisions and audit in SQL");
        }
        finally
        {
            // Only exact IDs and actor of this run; no user content or existing roles are changed.
            db.ChangeTracker.Clear();
            await using var transaction = await db.Database.BeginTransactionAsync();
            var ids = await db.Contents.Where(x => x.TranslationKey == translation).Select(x => x.Id).ToListAsync();
            await db.Revisions.Where(x => ids.Contains(x.ContentItemId)).ExecuteDeleteAsync();
            await db.Contents.Where(x => x.TranslationKey == translation).ExecuteDeleteAsync();
            await db.Activity.Where(x => x.Actor == run).ExecuteDeleteAsync();
            var fixtureUser = await manager.FindByIdAsync(user.Id);
            if (fixtureUser != null) IdentityCheck(await manager.DeleteAsync(fixtureUser));
            await transaction.CommitAsync();
            Check(!await db.Contents.AnyAsync(x => x.TranslationKey == translation)
                && !await db.Revisions.AnyAsync(x => x.Actor == run)
                && !await db.Activity.AnyAsync(x => x.Actor == run)
                && !await db.UserClaims.AnyAsync(x => x.UserId == user.Id)
                && !await db.Users.AnyAsync(x => x.Id == user.Id), "Temporary CMS account, claims, content, revisions and audit cleaned up");
        }
        var resultsPath = Path.Combine(root, "artifacts", "cms-local", run, "results.json");
        using var browserResults = JsonDocument.Parse(await File.ReadAllTextAsync(resultsPath));
        var browserCount = browserResults.RootElement.GetProperty("checks").GetArrayLength();
        await File.WriteAllTextAsync(Path.Combine(Path.GetDirectoryName(resultsPath)!, "sql-results.json"),
            JsonSerializer.Serialize(new { database = "WEBSITE_DB", server = "local", mode = visual?"visual-builder":"classic-cms", passed = count, cleanup = true }, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"Completed {browserCount} browser checks and {count} SQL/cleanup checks against local WEBSITE_DB.");
        Console.WriteLine("Evidence: " + resultsPath);
    }

    private static async Task RunBrowser(string script, string root, Dictionary<string, string>? environment)
    {
        var start = new ProcessStartInfo("python") { WorkingDirectory = root, UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        start.ArgumentList.Add(script);
        start.Environment["WEBSITE_TEST_ASSEMBLY"] = NhatTanWebsite.Tests.TestPaths.WebAssembly;
        if (environment == null) start.ArgumentList.Add("--preflight");
        else foreach (var entry in environment) start.Environment[entry.Key] = entry.Value;
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Could not launch browser acceptance.");
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(4));
        try { await process.WaitForExitAsync(timeout.Token); }
        catch (OperationCanceledException)
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync();
            throw new TimeoutException("Browser acceptance timed out; its process tree was stopped.");
        }
        var output = await stdout + await stderr;
        if (environment != null)
            foreach (var key in new[] { "CMS_LOCAL_PASSWORD", "ConnectionStrings__Website" })
                output = output.Replace(environment[key], "[redacted]", StringComparison.Ordinal);
        Console.Write(output);
        if (process.ExitCode != 0) throw new InvalidOperationException("Browser acceptance failed; see local evidence/logs. Exit code: " + process.ExitCode);
    }
}
