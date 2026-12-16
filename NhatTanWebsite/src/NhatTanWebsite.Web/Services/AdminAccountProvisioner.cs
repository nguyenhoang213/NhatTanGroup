using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NhatTanWebsite.Data;
using NhatTanWebsite.Domain;

namespace NhatTanWebsite.Services;

public static class AdminAccountProvisioner
{
    public static async Task Run(IServiceProvider services, IConfiguration config)
    {
        var connection = WebsiteConnection.Validate(config.GetConnectionString("Website"));
        var server = new SqlConnectionStringBuilder(connection).DataSource;
        if (!new[] { "localhost", ".", "(local)", "127.0.0.1", "tcp:127.0.0.1,1433", "tcp:localhost,1433", Environment.MachineName }
            .Contains(server, StringComparer.OrdinalIgnoreCase))
            throw new InvalidOperationException("Admin provisioning is restricted to local WEBSITE_DB.");
        var name = config["Bootstrap:UserName"] ?? throw new InvalidOperationException("Thiếu Bootstrap:UserName.");
        var password = config["Bootstrap:Password"] ?? throw new InvalidOperationException("Thiếu Bootstrap:Password.");
        var db = services.GetRequiredService<WebsiteDbContext>();
        if (!db.Database.IsSqlServer()) throw new InvalidOperationException("Admin provisioning requires local WEBSITE_DB on SQL Server.");
        if ((await db.Database.GetPendingMigrationsAsync()).Any())
            throw new InvalidOperationException("Áp migration bằng CLI riêng trước khi tạo tài khoản.");
        await using var transaction = await db.Database.BeginTransactionAsync();
        var user = await Create(services.GetRequiredService<UserManager<WebsiteUser>>(),
            services.GetRequiredService<RoleManager<IdentityRole>>(), name, password,
            config["Bootstrap:Email"]);
        await transaction.CommitAsync();
        Console.WriteLine("Created CMS account: " + user.UserName);
        Console.WriteLine("Role: SuperAdmin. Database: WEBSITE_DB (local).");
    }

    public static async Task<WebsiteUser> Create(UserManager<WebsiteUser> users, RoleManager<IdentityRole> roles,
        string name, string password, string? email = null)
    {
        name = name.Trim();
        if (string.IsNullOrWhiteSpace(name) || name.Contains('@'))
            throw new ArgumentException("Tên tài khoản bắt buộc và không chứa @; email dùng trường riêng.");
        if (await users.FindByNameAsync(name) != null)
            throw new InvalidOperationException("Tài khoản đã tồn tại; không đổi mật khẩu hoặc quyền tài khoản có sẵn.");
        var originalUniqueEmail = users.Options.User.RequireUniqueEmail;
        try
        {
            // Username-only accounts are allowed by this explicit CLI; restore options on every exit.
            email = string.IsNullOrWhiteSpace(email) ? null : email.Trim();
            users.Options.User.RequireUniqueEmail = email != null;
            var user = new WebsiteUser { UserName = name, Email = email, EmailConfirmed = false };
            Check(await users.CreateAsync(user, password));
            if (!await roles.RoleExistsAsync("SuperAdmin")) Check(await roles.CreateAsync(new("SuperAdmin")));
            Check(await users.AddToRoleAsync(user, "SuperAdmin"));
            return user;
        }
        finally
        {
            users.Options.User.RequireUniqueEmail = originalUniqueEmail;
        }
    }

    private static void Check(IdentityResult result)
    {
        if (!result.Succeeded) throw new InvalidOperationException(string.Join("; ", result.Errors.Select(x => x.Description)));
    }
}
