using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NhatTanHRM.Data;
using NhatTanHRM.Models;

var repoRoot = FindRepositoryRoot();
var appSettings = Path.Combine(repoRoot, "src", "NhatTanHRM.Web");
var configuration = new ConfigurationBuilder()
    .SetBasePath(appSettings)
    .AddJsonFile("appsettings.json", optional: true)
    .AddJsonFile("appsettings.Development.json", optional: true)
    .AddUserSecrets("8c8f5376-e2f1-41ab-8b37-3802d01ebcc9", optional: true)
    .AddEnvironmentVariables()
    .Build();

var connection = configuration.GetConnectionString("DefaultConnection");
var recoveryToken = configuration["SuperAdminRecovery:Token"] ?? Environment.GetEnvironmentVariable("SUPERADMIN_RECOVERY_TOKEN");
if (string.IsNullOrWhiteSpace(connection) || string.IsNullOrWhiteSpace(recoveryToken))
{
    Console.Error.WriteLine("Thiếu ConnectionStrings:DefaultConnection hoặc SUPERADMIN_RECOVERY_TOKEN trong secret của môi trường.");
    return 2;
}

Console.Write("Mã xác thực khôi phục: ");
var suppliedToken = Console.ReadLine() ?? "";
if (!CryptographicEquals(suppliedToken, recoveryToken))
{
    Console.Error.WriteLine("Xác thực thất bại.");
    return 3;
}

var services = new ServiceCollection();
services.AddLogging();
services.AddHttpContextAccessor();
services.AddDbContext<ApplicationDbContext>(options => options.UseSqlServer(connection));
services.AddIdentityCore<ApplicationUser>(options =>
{
    options.Password.RequireDigit = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireUppercase = true;
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequiredLength = 8;
}).AddRoles<IdentityRole>().AddEntityFrameworkStores<ApplicationDbContext>().AddDefaultTokenProviders();
await using var provider = services.BuildServiceProvider();
var db = provider.GetRequiredService<ApplicationDbContext>();
var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();

var owners = await (from link in db.UserRoles.AsNoTracking()
                    join role in db.Roles.AsNoTracking() on link.RoleId equals role.Id
                    join user in db.Users.AsNoTracking() on link.UserId equals user.Id
                    where role.NormalizedName == "SUPERADMIN"
                    select new { user.Id, user.UserName }).ToListAsync();
if (owners.Count != 1)
{
    Console.Error.WriteLine($"Không thực hiện: database có {owners.Count} tài khoản SuperAdmin. Cần xác minh thủ công; tool không tự chọn hay thay đổi tài khoản.");
    return 4;
}

Console.WriteLine($"Tài khoản SuperAdmin duy nhất: {owners[0].UserName} (UserId {owners[0].Id})");
Console.Write("Nhập chính xác UserId để xác nhận: ");
if (!string.Equals(Console.ReadLine(), owners[0].Id, StringComparison.Ordinal))
{
    Console.Error.WriteLine("UserId không khớp; đã hủy.");
    return 5;
}

Console.Write("Mật khẩu mới: ");
var password = ReadSecret();
Console.Write("Nhập lại mật khẩu mới: ");
var confirm = ReadSecret();
if (password.Length < 8 || !string.Equals(password, confirm, StringComparison.Ordinal))
{
    Console.Error.WriteLine("Mật khẩu không hợp lệ hoặc không khớp.");
    return 6;
}

var target = await userManager.FindByIdAsync(owners[0].Id);
if (target is null || !await userManager.IsInRoleAsync(target, "SuperAdmin"))
{
    Console.Error.WriteLine("Tài khoản đã thay đổi trong lúc thao tác; đã hủy.");
    return 7;
}

await using var transaction = await db.Database.BeginTransactionAsync();
var token = await userManager.GeneratePasswordResetTokenAsync(target);
var result = await userManager.ResetPasswordAsync(target, token, password);
if (!result.Succeeded)
{
    await transaction.RollbackAsync();
    Console.Error.WriteLine(string.Join(Environment.NewLine, result.Errors.Select(error => error.Description)));
    return 8;
}

await userManager.UpdateSecurityStampAsync(target);
db.PermissionAuditLogs.Add(new PermissionAuditLog
{
    ActorUserId = "out-of-band-recovery",
    SubjectUserId = target.Id,
    Action = "SuperAdminPasswordRecovered",
    EntityType = "AspNetUsers",
    EntityKey = target.Id,
    BeforeJson = System.Text.Json.JsonSerializer.Serialize(new { target.UserName, PasswordChanged = false }),
    AfterJson = System.Text.Json.JsonSerializer.Serialize(new { target.UserName, PasswordChanged = true }),
    Reason = "Xác thực qua secret môi trường và xác nhận UserId trên console.",
    CreatedAtUtc = DateTime.UtcNow
});
await db.SaveChangesAsync();
await transaction.CommitAsync();
Console.WriteLine("Đã đổi mật khẩu và ghi audit. Mật khẩu/token không được ghi vào log.");
return 0;

static string FindRepositoryRoot()
{
    for (var current = new DirectoryInfo(Directory.GetCurrentDirectory()); current is not null; current = current.Parent)
        if (File.Exists(Path.Combine(current.FullName, "NhatTanHRM.slnx"))) return current.FullName;
    throw new DirectoryNotFoundException("Hãy chạy tool từ thư mục kho NhatTanHRM.");
}

static bool CryptographicEquals(string supplied, string expected)
{
    var left = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(supplied));
    var right = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(expected));
    return System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(left, right);
}

static string ReadSecret()
{
    var chars = new List<char>();
    while (true)
    {
        var key = Console.ReadKey(intercept: true);
        if (key.Key == ConsoleKey.Enter) { Console.WriteLine(); break; }
        if (key.Key == ConsoleKey.Backspace) { if (chars.Count > 0) chars.RemoveAt(chars.Count - 1); continue; }
        if (!char.IsControl(key.KeyChar)) chars.Add(key.KeyChar);
    }
    return new string(chars.ToArray());
}
