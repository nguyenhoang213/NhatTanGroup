using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using NhatTanMail.Services;

namespace NhatTanMail.Data;

public static class Permissions
{
    public const string Dashboard = "admin.dashboard";
    public const string Accounts = "admin.accounts";
    public const string Domains = "admin.domains";
    public const string Addresses = "admin.addresses";
    public const string Security = "admin.security";
    public static readonly string[] All = [Dashboard, Accounts, Domains, Addresses, Security];
}

public static class Seed
{
    public const string DemoPassword = "DemoMail!2026";

    public static async Task InitializeAsync(IServiceProvider services, MailOptions options, IConfiguration config)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MailDb>();
        if (options.Demo)
            await db.Database.EnsureCreatedAsync();
        else if (config.GetValue<bool>("Database:ApplyMigrations"))
            await db.Database.MigrateAsync();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in new[] { "SuperAdmin", "MailAdmin", "Employee" })
            if (!await roles.RoleExistsAsync(role))
                Ensure(await roles.CreateAsync(new IdentityRole(role)));
        var mailAdmin = (await roles.FindByNameAsync("MailAdmin"))!;
        var claims = await roles.GetClaimsAsync(mailAdmin);
        foreach (var permission in Permissions.All.Where(x => x != Permissions.Security))
            if (!claims.Any(x => x.Type == "permission" && x.Value == permission))
                Ensure(await roles.AddClaimAsync(mailAdmin, new System.Security.Claims.Claim("permission", permission)));
        var users = scope.ServiceProvider.GetRequiredService<UserManager<MailUser>>();
        if (!options.Demo)
        {
            var email = config["Bootstrap:Email"];
            var password = config["Bootstrap:Password"];
            if (!string.IsNullOrWhiteSpace(email) && !string.IsNullOrWhiteSpace(password)
                && await users.FindByEmailAsync(email) is null)
                await CreateAsync(users, email, "Quản trị hệ thống", "SuperAdmin", password);
            return;
        }

        var employee = await CreateAsync(users, "minh@" + options.Domain, "Nguyễn Hoàng Minh", "Employee", DemoPassword);
        await CreateAsync(users, "admin@" + options.Domain, "Quản trị Nhật Tân", "SuperAdmin", DemoPassword);
        await CreateAsync(users, "linh@" + options.Domain, "Trần Khánh Linh", "Employee", DemoPassword);
        employee.Signature = "<p>Trân trọng,<br>Nguyễn Hoàng Minh<br>Nhật Tân Group</p>";
        await users.UpdateAsync(employee);
        if (await db.Mail.AnyAsync())
            return;

        var samples = new (string Name, string Address, string Subject, string Preview, bool File)[]
        {
            ("Trần Khánh Linh", "linh", "Kế hoạch triển khai tuần này", "Em gửi anh bản cập nhật kế hoạch triển khai để mọi người cùng nắm tiến độ.", true),
            ("Phòng Nhân sự", "nhansu", "Lịch nghỉ và làm việc tháng 12", "Phòng Nhân sự gửi thông báo lịch làm việc và các mốc thời gian cần lưu ý.", true),
            ("Phạm Tuấn Anh", "tuananh", "Tài liệu họp ban điều hành", "Anh Minh xem trước các nội dung cần thống nhất trong cuộc họp thứ Sáu nhé.", false),
            ("Nguyễn Thu Hà", "thuha", "Re: Cập nhật hồ sơ chi nhánh", "Em đã cập nhật thông tin và bổ sung danh sách liên hệ mới của chi nhánh.", false),
            ("Bộ phận Kế toán", "ketoan", "Đối soát chi phí tháng 11", "Nhờ các bộ phận kiểm tra và phản hồi giúp trước ngày 16/12.", true),
            ("Lê Đức Huy", "duchuy", "Xác nhận lịch khảo sát công trình", "Đội kỹ thuật đã xác nhận lịch. Em gửi thêm vị trí tập trung trong thư này.", false),
            ("Ban Truyền thông", "truyenthong", "Ảnh hoạt động nội bộ", "Bộ ảnh hoạt động tuần qua đã sẵn sàng để các phòng ban tham khảo.", false),
            ("Văn phòng Nhật Tân", "vanphong", "Thông báo bảo trì hệ thống", "Hệ thống nội bộ sẽ được bảo trì định kỳ vào cuối tuần này.", false),
            ("Đỗ Mai Anh", "maianh", "Quy trình tiếp nhận yêu cầu mới", "Em gửi lại quy trình đã thống nhất cùng các biểu mẫu áp dụng.", false),
            ("Ngô Quang Hải", "quanghai", "Tổng hợp báo cáo vận hành", "Anh Minh xem giúp em phần tổng hợp trước khi gửi cho các chi nhánh.", false),
            ("Phòng Hành chính", "hanhchinh", "Đăng ký phòng họp tháng 12", "Lịch phòng họp tháng này đã được cập nhật để các bộ phận đăng ký.", false),
            ("Trần Khánh Linh", "linh", "Xác nhận nội dung bản tin nội bộ", "Em đã chỉnh bản tin theo góp ý. Anh xem lại giúp em trước khi duyệt.", false)
        };
        for (var i = 0; i < samples.Length; i++)
        {
            var s = samples[i];
            db.Mail.Add(new StoredMail
            {
                OwnerId = employee.Id, From = s.Address + "@" + options.Domain, SenderName = s.Name,
                To = employee.Email!, Subject = s.Subject,
                Html = $"<p>Chào anh Minh,</p><p>{s.Preview}</p><p>Nếu có nội dung cần bổ sung, anh phản hồi giúp em qua email này trước buổi họp tiếp theo nhé.</p><p>Cảm ơn anh,<br>{s.Name}</p>",
                MessageId = $"demo-{i}@{options.Domain}", Date = DateTimeOffset.UtcNow.AddMinutes(-30 - i * 535),
                Read = i is not (0 or 1 or 3 or 6), Starred = i is 2 or 5, Important = i is 1 or 4,
                Files = s.File ? [new MailFile { Name = "Ghi-chu.txt", Bytes = System.Text.Encoding.UTF8.GetBytes(s.Preview), MediaType = "text/plain" }] : []
            });
        }
        db.Mail.Add(new StoredMail { OwnerId = employee.Id, Folder = "drafts", To = "linh@" + options.Domain,
            Subject = "Góp ý kế hoạch vận hành", Html = "<p>Chào Linh,</p><p>Anh gửi một số góp ý cho kế hoạch tuần tới.</p>" });
        db.Settings.Add(new MailSetting { OwnerId = employee.Id, Kind = "folder", Key = "projects", Value = "Dự án" });
        db.Settings.Add(new MailSetting { OwnerId = employee.Id, Kind = "folder", Key = "internal", Value = "Nội bộ" });
        db.Contacts.Add(new Contact { OwnerId = employee.Id, Name = "Phòng Hành chính", Email = "hanhchinh@" + options.Domain, Group = "Văn phòng" });
        await db.SaveChangesAsync();
    }

    private static async Task<MailUser> CreateAsync(UserManager<MailUser> users, string email, string name, string role, string password)
    {
        if (await users.FindByEmailAsync(email) is { } existing)
            return existing;
        var user = new MailUser { UserName = email, Email = email, DisplayName = name, EmailConfirmed = true,
            Branch = "Trụ sở chính", Department = role == "Employee" ? "Vận hành" : "Công nghệ" };
        Ensure(await users.CreateAsync(user, password));
        Ensure(await users.AddToRoleAsync(user, role));
        return user;
    }

    public static void Ensure(IdentityResult result)
    {
        if (!result.Succeeded)
            throw new InvalidOperationException(string.Join(" ", result.Errors.Select(x => x.Description)));
    }
}
