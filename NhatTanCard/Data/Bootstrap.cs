using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using NhatTanCard.Models;
using NhatTanCard.Services;

namespace NhatTanCard.Data;

public static class Bootstrap
{
    public static async Task Initialize(IServiceProvider services, IConfiguration configuration)
    {
        var db = services.GetRequiredService<CardDb>();
        await db.Database.MigrateAsync();
        var name = configuration["Bootstrap:Username"];
        var password = configuration["Bootstrap:Password"];
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(password)) return;
        var roles = services.GetRequiredService<RoleManager<IdentityRole>>();
        var users = services.GetRequiredService<UserManager<CardUser>>();
        if (!await roles.RoleExistsAsync(Perm.Admin)) Ensure(await roles.CreateAsync(new IdentityRole(Perm.Admin)));
        if ((await users.GetUsersInRoleAsync(Perm.Admin)).Count > 0) return;
        if (await users.FindByNameAsync(name) != null)
            throw new InvalidOperationException("Tên đăng nhập khởi tạo đã được sử dụng.");
        await using var transaction = await db.Database.BeginTransactionAsync();
        var user = new CardUser { UserName = name };
        Ensure(await users.CreateAsync(user, password));
        Ensure(await users.AddToRoleAsync(user, Perm.Admin));
        db.Audits.Add(new Audit { Actor = name, Action = "Khởi tạo tài khoản quản trị" });
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    private static void Ensure(IdentityResult result)
    {
        if (!result.Succeeded) throw new InvalidOperationException(string.Join(" ", result.Errors.Select(x => x.Description)));
    }
}

