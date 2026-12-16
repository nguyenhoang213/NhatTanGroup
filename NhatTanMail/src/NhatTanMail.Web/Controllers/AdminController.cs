using ClosedXML.Excel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MimeKit;
using NhatTanMail.Data;
using NhatTanMail.Services;
using System.Text.RegularExpressions;

namespace NhatTanMail.Controllers;

[Authorize, Route("Admin")]
public sealed partial class AdminController(MailDb db, UserManager<MailUser> users, MailOptions options,
    IDataProtectionProvider protection, MailcowApi server, DomainDiagnostics diagnostics, SharedMailboxProvisioner sharing,
    MailServerHealth health) : Controller
{
    [HttpGet("")]
    public IActionResult Index()
    {
        var available = Permissions.All.Where(x => User.IsInRole("SuperAdmin") || User.HasClaim("permission", x)).ToArray();
        if (available.Length == 0)
            return Forbid();
        ViewBag.Demo = options.Demo;
        ViewBag.Permissions = string.Join(',', available);
        ViewBag.CanAssign = User.IsInRole("SuperAdmin");
        return View();
    }

    [HttpGet("api/dashboard"), Authorize(Policy = Permissions.Dashboard)]
    public async Task<IActionResult> Dashboard(CancellationToken ct)
    {
        var total = await db.Users.CountAsync(ct);
        var active = await db.Users.CountAsync(x => !x.Disabled, ct);
        long? used = options.Demo ? (await db.Files.Select(x => (long?)x.Bytes.Length).SumAsync(ct) ?? 0) : null;
        int? received = options.Demo ? await db.Mail.CountAsync(x => x.Folder == "inbox", ct) : null;
        int? spam = options.Demo ? await db.Mail.CountAsync(x => x.Folder == "spam", ct) : null;
        var sent = await db.Deliveries.CountAsync(x => x.Status == "Sent", ct);
        int? scanned = null;
        var pending = await db.Deliveries.CountAsync(x => x.Status == "Queued", ct);
        var stale = DateTimeOffset.UtcNow - DeliveryWorker.UnconfirmedAfter;
        var alerts = await db.Deliveries.CountAsync(x => x.Status == "Unknown" || x.Status == "Failed" ||
            (x.Status == "Sending" && x.Updated < stale), ct);
        var status = options.Demo ? "Mô phỏng trực tuyến" : "Chưa xác nhận kết nối";
        var protocols = health.CheckAsync(ct);
        if (!options.Demo)
        {
            var mailboxRequest = TryReadServerAsync("get/mailbox/all", ct);
            var statsRequest = TryReadServerAsync("get/logs/rspamd-stats", ct);
            var mailboxes = await mailboxRequest;
            if (mailboxes.ValueKind == System.Text.Json.JsonValueKind.Array)
            {
                status = "Mailcow API trực tuyến";
                used = mailboxes.EnumerateArray().Sum(x => x.TryGetProperty("quota_used", out var value) &&
                    long.TryParse(value.ToString(), out var bytes) ? bytes : 0);
            }
            else if (mailboxes.ValueKind == System.Text.Json.JsonValueKind.Undefined)
                status = "Không kết nối được Mailcow API";
            var stats = await statsRequest;
            if (stats.ValueKind == System.Text.Json.JsonValueKind.Object)
            {
                scanned = ReadInt(stats, "scanned");
                if (stats.TryGetProperty("actions", out var actions) && actions.ValueKind == System.Text.Json.JsonValueKind.Object)
                    spam = ReadInt(actions, "reject");
            }
        }
        var protocolStatuses = await protocols;
        return Json(new { total, active, used, received, spam, scanned, sent, pending, alerts, status,
            protocolStatuses.Imap, protocolStatuses.Smtp, options.Demo });
    }

    [HttpGet("api/accounts"), Authorize(Policy = Permissions.Accounts)]
    public async Task<IActionResult> Accounts(string? q, int page, CancellationToken ct)
    {
        var term = (q ?? "").Trim();
        var source = db.Users.Where(x => term == "" || x.Email!.Contains(term) || x.DisplayName.Contains(term) ||
            x.Branch.Contains(term) || x.Department.Contains(term));
        var items = await source.OrderBy(x => x.Email).Skip((Math.Clamp(page, 1, 1000) - 1) * 50).Take(51)
            .Select(x => new { x.Id, x.Email, x.DisplayName, x.Branch, x.Department, x.QuotaMiB, x.Disabled,
                x.MailProvisioned, x.TwoFactorEnabled }).ToListAsync(ct);
        return Json(new { items = items.Take(50), more = items.Count > 50 });
    }

    [HttpPost("api/accounts"), Authorize(Policy = Permissions.Accounts)]
    public Task<IActionResult> Create([FromBody] AdminAccount input, CancellationToken ct) => Run(async () =>
    {
        var user = await CreateAsync(input, ct);
        return Json(new { user.Id, user.Email });
    });

    private async Task<MailUser> CreateAsync(AdminAccount input, CancellationToken ct)
    {
        var email = Address(input.Email);
        var domain = email[(email.LastIndexOf('@') + 1)..];
        if (domain != options.Domain && !await db.Settings.AnyAsync(x => x.OwnerId == "" && x.Kind == "domain" && x.Key == domain, ct))
            throw new InvalidOperationException("Tên miền chưa được khai báo.");
        if (await users.FindByEmailAsync(email) is not null)
            throw new InvalidOperationException("Tài khoản đã tồn tại.");
        var password = input.Password ?? "";
        var minimum = users.Options.Password.RequiredLength;
        if (password.Length < minimum || password.Length > 200)
            throw new InvalidOperationException($"Mật khẩu từ {minimum} đến 200 ký tự.");
        var user = new MailUser { UserName = email, Email = email, EmailConfirmed = true, Disabled = !options.Demo };
        Assign(user, input);
        Seed.Ensure(await users.CreateAsync(user, password));
        Seed.Ensure(await users.AddToRoleAsync(user, "Employee"));
        if (!options.Demo)
        {
            try
            {
                await server.CallAsync("add/mailbox", new { local_part = email[..email.IndexOf('@')], domain,
                    name = user.DisplayName, quota = user.QuotaMiB, password, password2 = password,
                    active = "1", force_pw_update = "0", tls_enforce_in = "1", tls_enforce_out = "1" }, ct);
            }
            catch
            {
                await AuditAsync("account.provision-pending", email, ct);
                throw;
            }
            user.MailSecret = MailPassword.Protect(password, protection);
            user.Disabled = false;
        }
        user.MailProvisioned = true;
        Seed.Ensure(await users.UpdateAsync(user));
        await AuditAsync("account.created", email, ct);
        return user;
    }

    [HttpPut("api/accounts/{id}"), Authorize(Policy = Permissions.Accounts)]
    public Task<IActionResult> Update(string id, [FromBody] AdminAccount input, CancellationToken ct) => Run(async () =>
    {
        var user = await ManageableAsync(id);
        Assign(user, input);
        if (!options.Demo && user.MailProvisioned)
            await EditMailboxAsync(user, new { name = user.DisplayName, quota = user.QuotaMiB }, ct);
        Seed.Ensure(await users.UpdateAsync(user));
        await AuditAsync("account.updated", user.Email!, ct);
        return NoContent();
    });

    [HttpPost("api/accounts/{id}/state"), Authorize(Policy = Permissions.Accounts)]
    public Task<IActionResult> State(string id, [FromBody] AccountState input, CancellationToken ct) => Run(async () =>
    {
        var user = await ManageableAsync(id);
        if (!options.Demo)
        {
            if (!user.MailProvisioned)
                throw new InvalidOperationException("Cần xác nhận tạo Mailcow trước khi mở tài khoản.");
            await EditMailboxAsync(user, new { active = input.Disabled ? "0" : "1" }, ct);
        }
        user.Disabled = input.Disabled;
        Seed.Ensure(await users.UpdateAsync(user));
        Seed.Ensure(await users.UpdateSecurityStampAsync(user));
        await AuditAsync(input.Disabled ? "account.disabled" : "account.enabled", user.Email!, ct);
        return NoContent();
    });

    [HttpPost("api/accounts/{id}/password"), Authorize(Policy = Permissions.Accounts)]
    public Task<IActionResult> Password(string id, [FromBody] AdminAccount input, CancellationToken ct) => Run(async () =>
    {
        var user = await ManageableAsync(id);
        var password = input.Password ?? "";
        var minimum = users.Options.Password.RequiredLength;
        if (password.Length < minimum || password.Length > 200)
            throw new InvalidOperationException($"Mật khẩu từ {minimum} đến 200 ký tự.");
        foreach (var validator in users.PasswordValidators)
            Seed.Ensure(await validator.ValidateAsync(users, user, password));
        if (!options.Demo)
        {
            await EditMailboxAsync(user, new { password, password2 = password }, ct);
            user.MailSecret = MailPassword.Protect(password, protection);
            user.MailProvisioned = true;
        }
        var token = await users.GeneratePasswordResetTokenAsync(user);
        Seed.Ensure(await users.ResetPasswordAsync(user, token, password));
        await AuditAsync("account.password-reset", user.Email!, ct);
        return NoContent();
    });

    [HttpPost("api/accounts/{id}/sync"), Authorize(Policy = Permissions.Accounts)]
    public Task<IActionResult> Sync(string id, CancellationToken ct) => Run(async () =>
    {
        var user = await ManageableAsync(id);
        if (!options.Demo)
        {
            var result = await server.CallAsync("get/mailbox/" + Uri.EscapeDataString(user.Email!), null, ct);
            if (result.ValueKind != System.Text.Json.JsonValueKind.Object ||
                !result.TryGetProperty("username", out var username) || !string.Equals(username.GetString(), user.Email, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Không tìm thấy hộp thư tương ứng trên Mailcow.");
            user.MailProvisioned = true;
            if (result.TryGetProperty("active", out var active))
                user.Disabled = active.ToString() is "0" or "2" or "false";
            if (result.TryGetProperty("quota", out var quota) && long.TryParse(quota.ToString(), out var bytes))
                user.QuotaMiB = (int)Math.Clamp(bytes / 1048576, 1, 1048576);
            Seed.Ensure(await users.UpdateAsync(user));
            if (user.Disabled)
                Seed.Ensure(await users.UpdateSecurityStampAsync(user));
        }
        await AuditAsync("account.sync", user.Email!, ct);
        return NoContent();
    });

    private Task<System.Text.Json.JsonElement> EditMailboxAsync(MailUser user, object attr, CancellationToken ct) =>
        server.CallAsync("edit/mailbox", new { items = new[] { user.Email }, attr }, ct);

    [HttpGet("api/accounts/export"), Authorize(Policy = Permissions.Accounts)]
    public async Task<IActionResult> Export(CancellationToken ct)
    {
        using var document = new XLWorkbook();
        var sheet = document.AddWorksheet("TaiKhoan");
        var headers = new[] { "Email", "DisplayName", "Branch", "Department", "QuotaMiB", "Disabled" };
        for (var c = 0; c < headers.Length; c++)
            sheet.Cell(1, c + 1).Value = headers[c];
        var accounts = await db.Users.OrderBy(x => x.Email).Select(x => new { x.Email, x.DisplayName, x.Branch, x.Department, x.QuotaMiB, x.Disabled }).ToListAsync(ct);
        for (var i = 0; i < accounts.Count; i++)
        {
            var user = accounts[i];
            sheet.Cell(i + 2, 1).Value = user.Email;
            sheet.Cell(i + 2, 2).Value = user.DisplayName;
            sheet.Cell(i + 2, 3).Value = user.Branch;
            sheet.Cell(i + 2, 4).Value = user.Department;
            sheet.Cell(i + 2, 5).Value = user.QuotaMiB;
            sheet.Cell(i + 2, 6).Value = user.Disabled;
        }
        using var stream = new MemoryStream();
        document.SaveAs(stream);
        return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "NhatTanMail-TaiKhoan.xlsx");
    }

    [HttpPost("api/accounts/import"), Authorize(Policy = Permissions.Accounts), RequestSizeLimit(1100000)]
    public Task<IActionResult> Import(IFormFile file, CancellationToken ct) => Run(async () =>
    {
        if (file is null || file.Length is < 1 or > 1000000 || !file.FileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Chọn tệp Excel .xlsx tối đa 1 MB.");
        using var stream = file.OpenReadStream();
        using (var zip = new System.IO.Compression.ZipArchive(stream, System.IO.Compression.ZipArchiveMode.Read, true))
            if (zip.Entries.Sum(x => x.Length) > 12_000_000)
                throw new InvalidOperationException("Tệp Excel vượt quá giới hạn giải nén.");
        stream.Position = 0;
        using var workbook = new XLWorkbook(stream);
        var sheet = workbook.Worksheet(1);
        var last = sheet.LastRowUsed()?.RowNumber() ?? 1;
        if (last > 101 || sheet.Cell("F1").GetString() != "Password")
            throw new InvalidOperationException("Dùng các cột Email, DisplayName, Branch, Department, QuotaMiB, Password và tối đa 100 dòng.");
        var rows = new List<object>();
        for (var row = 2; row <= last; row++)
        {
            var cells = Enumerable.Range(1, 6).Select(c => sheet.Cell(row, c)).ToArray();
            if (cells.All(x => x.IsEmpty()))
                continue;
            try
            {
                if (cells.Any(x => x.HasFormula) || !cells[4].TryGetValue<int>(out var quota))
                    throw new InvalidOperationException("Công thức hoặc dung lượng không hợp lệ.");
                await CreateAsync(new AdminAccount(cells[0].GetString(), cells[1].GetString(),
                    cells[2].GetString(), cells[3].GetString(), quota, cells[5].GetString()), ct);
                rows.Add(new { row, status = "Đã tạo" });
            }
            catch (Exception ex) when (ex is InvalidOperationException or HttpRequestException or DbUpdateException)
            {
                foreach (var entry in db.ChangeTracker.Entries().Where(x => x.State != EntityState.Unchanged).ToArray())
                    entry.State = EntityState.Detached;
                rows.Add(new { row, status = ex is InvalidOperationException ? ex.Message : "Cần kiểm tra trạng thái tài khoản." });
            }
        }
        return Json(rows);
    });

    [HttpGet("api/domains"), Authorize(Policy = Permissions.Domains)]
    public Task<IActionResult> Domains(CancellationToken ct) => Configuration("domain", ct);

    [HttpGet("api/addresses"), Authorize(Policy = Permissions.Addresses)]
    public Task<IActionResult> Addresses(CancellationToken ct) => Configuration("address", ct);

    private async Task<IActionResult> Configuration(string kind, CancellationToken ct)
    {
        var items = await db.Settings.Where(x => x.OwnerId == "" && x.Kind == kind).OrderBy(x => x.Key)
            .Select(x => new { x.Key, x.Value }).ToListAsync(ct);
        if (kind == "domain" && !items.Any(x => x.Key == options.Domain))
            items.Insert(0, new { Key = options.Domain, Value = "Tên miền chính" });
        return Json(items);
    }

    [HttpPost("api/domains"), Authorize(Policy = Permissions.Domains)]
    public Task<IActionResult> AddDomain([FromBody] ConfigurationInput input, CancellationToken ct) => Run(async () =>
    {
        var domain = Domain(input.Key);
        if (!options.Demo && input.Type == "provision")
            await server.CallAsync("add/domain", new { domain, description = input.Value ?? "", active = "1", key_size = 2048 }, ct);
        await SaveConfigurationAsync("domain", domain, input.Value ?? "", ct);
        await AuditAsync("domain.registered", domain, ct);
        return NoContent();
    });

    [HttpGet("api/domains/check"), Authorize(Policy = Permissions.Domains)]
    public Task<IActionResult> CheckDomain(string domain, string? selector, CancellationToken ct) => Run(async () =>
    {
        var name = Domain(domain);
        if (name != options.Domain && !await db.Settings.AnyAsync(x => x.OwnerId == "" && x.Kind == "domain" && x.Key == name, ct))
            return NotFound();
        return Json(await diagnostics.CheckAsync(name, selector, ct));
    });

    [HttpPost("api/addresses"), Authorize(Policy = Permissions.Addresses)]
    public Task<IActionResult> AddAddress([FromBody] ConfigurationInput input, CancellationToken ct) => Run(async () =>
    {
        var address = Address(input.Key);
        var domain = address[(address.LastIndexOf('@') + 1)..];
        if (domain != options.Domain && !await db.Settings.AnyAsync(x => x.Kind == "domain" && x.Key == domain, ct))
            throw new InvalidOperationException("Tên miền chưa được khai báo.");
        var kind = input.Type;
        if (kind is not ("alias" or "group" or "forward" or "shared"))
            throw new InvalidOperationException("Loại địa chỉ không hợp lệ.");
        var destination = string.Join(',', MailContent.ParseAddresses(input.Value).Mailboxes.Select(x => x.Address));
        if (destination.Length is < 3 or > 2000)
            throw new InvalidOperationException("Cần nhập ít nhất một địa chỉ đích.");
        if (kind == "shared" && options.Demo)
        {
            var members = destination.Split(',').Select(x => x.ToUpperInvariant()).Distinct().ToArray();
            if (await db.Users.CountAsync(x => members.Contains(x.NormalizedEmail!) && !x.Disabled, ct) != members.Length)
                throw new InvalidOperationException("Thành viên hộp thư dùng chung phải là tài khoản nội bộ đang hoạt động.");
        }
        var existing = await db.Settings.SingleOrDefaultAsync(x => x.OwnerId == "" && x.Kind == "address" && x.Key == address, ct);
        if (existing is not null && !existing.Value.StartsWith(kind + "|", StringComparison.Ordinal))
            throw new InvalidOperationException("Địa chỉ đã đăng ký dưới loại khác.");
        if (!options.Demo)
        {
            if (kind == "shared")
                await sharing.ApplyAsync(address, destination, ct);
            else if (existing is not null)
                await server.CallAsync("edit/alias", new { items = new[] { address },
                    attr = new Dictionary<string, object> { ["goto"] = destination, ["active"] = "1" } }, ct);
            else
                await server.CallAsync("add/alias", new Dictionary<string, object> { ["address"] = address, ["goto"] = destination, ["active"] = "1" }, ct);
        }
        await SaveConfigurationAsync("address", address, kind + "|" + destination, ct);
        await AuditAsync("address.updated", address, ct);
        return NoContent();
    });

    [HttpGet("api/security"), Authorize(Policy = Permissions.Security)]
    public async Task<IActionResult> Security(CancellationToken ct)
    {
        var logs = await db.Audit.OrderByDescending(x => x.At).Take(100).ToListAsync(ct);
        var jobs = await db.Deliveries.OrderByDescending(x => x.Updated).Take(100)
            .Select(x => new { x.Id, x.Due, x.Status, x.Note }).ToListAsync(ct);
        var usersList = await db.Users.OrderBy(x => x.Email).Take(100).Select(x => new { x.Id, x.Email, x.TwoFactorEnabled }).ToListAsync(ct);
        var since = DateTimeOffset.UtcNow.AddHours(-1);
        var alerts = await db.Audit.Where(x => x.Action == "login.failed" && x.At >= since)
            .GroupBy(x => x.Actor).Where(x => x.Count() >= 5)
            .Select(x => new { Account = x.Key, Count = x.Count() }).OrderByDescending(x => x.Count).Take(30).ToListAsync(ct);
        var mailQueue = options.Demo ? default : await TryReadServerAsync("get/mailq/all", ct);
        var postfix = mailQueue.ValueKind == System.Text.Json.JsonValueKind.Array
            ? mailQueue.EnumerateArray().Take(100).Select(x => new
            {
                Id = ReadText(x, "queue_id"), State = ReadText(x, "queue_name"), Size = ReadInt(x, "message_size")
            }).ToArray()
            : null;
        return Json(new { logs, jobs, users = usersList, alerts, postfix, permissions = Permissions.All });
    }

    [HttpPost("api/security/mail-policy"), Authorize(Policy = Permissions.Security)]
    public Task<IActionResult> MailPolicy([FromBody] MailPolicyInput input, CancellationToken ct) => Run(async () =>
    {
        var user = await ManageableAsync(input.Id ?? "");
        if (input.Action == "rate")
        {
            if (input.Limit is < 0 or > 100000 || input.Frame is not ("m" or "h" or "d"))
                throw new InvalidOperationException("Giới hạn gửi không hợp lệ.");
            if (!options.Demo)
                await server.CallAsync("edit/rl-mbox", new { items = new[] { user.Email },
                    attr = new { rl_value = input.Limit, rl_frame = input.Frame } }, ct);
            else
            {
                var rate = await db.Settings.SingleOrDefaultAsync(x => x.OwnerId == user.Id && x.Kind == "smtp" && x.Key == "rate", ct);
                if (rate is null)
                    db.Settings.Add(new MailSetting { OwnerId = user.Id, Kind = "smtp", Key = "rate", Value = $"{input.Limit}/{input.Frame}" });
                else
                    rate.Value = $"{input.Limit}/{input.Frame}";
            }
        }
        else if (input.Action is "allow" or "block")
        {
            var sender = Address(input.Sender);
            if (!options.Demo)
                await server.CallAsync("add/mailbox-policy", new { username = user.Email,
                    object_list = input.Action == "allow" ? "wl" : "bl", object_from = sender }, ct);
            else
            {
                var rules = await db.Rules.Where(x => x.OwnerId == user.Id && x.Sender == sender &&
                    x.Subject == "" && (x.Target == "allow" || x.Target == "block")).ToListAsync(ct);
                db.Rules.RemoveRange(rules);
                db.Rules.Add(new MailRule { OwnerId = user.Id, Sender = sender, Target = input.Action });
            }
        }
        else
            throw new InvalidOperationException("Chính sách thư không hợp lệ.");
        await AuditAsync("mail-policy." + input.Action, user.Email!, ct);
        return NoContent();
    });

    private async Task<System.Text.Json.JsonElement> TryReadServerAsync(string path, CancellationToken ct)
    {
        try { return await server.CallAsync(path, null, ct); }
        catch (Exception ex) when ((ex is HttpRequestException or InvalidOperationException or
            System.Text.Json.JsonException or TaskCanceledException) && !ct.IsCancellationRequested)
        {
            return default;
        }
    }

    private static string? ReadText(System.Text.Json.JsonElement source, string key) =>
        source.TryGetProperty(key, out var value) ? value.ToString() : null;

    private static int? ReadInt(System.Text.Json.JsonElement source, string key) =>
        int.TryParse(ReadText(source, key), out var value) ? value : null;

    [HttpPost("api/security/permission"), Authorize(Roles = "SuperAdmin")]
    public Task<IActionResult> Grant([FromBody] GrantInput input, CancellationToken ct) => Run(async () =>
    {
        var user = await users.FindByIdAsync(input.Id ?? "") ?? throw new InvalidOperationException("Không tìm thấy tài khoản.");
        if (!Permissions.All.Contains(input.Permission))
            throw new InvalidOperationException("Quyền không hợp lệ.");
        var claim = new System.Security.Claims.Claim("permission", input.Permission!);
        var present = (await users.GetClaimsAsync(user)).Any(x => x.Type == claim.Type && x.Value == claim.Value);
        if (input.Grant && !present)
            Seed.Ensure(await users.AddClaimAsync(user, claim));
        if (!input.Grant && present)
            Seed.Ensure(await users.RemoveClaimAsync(user, claim));
        Seed.Ensure(await users.UpdateSecurityStampAsync(user));
        await AuditAsync(input.Grant ? "permission.granted" : "permission.revoked", $"{user.Email} {input.Permission}", ct);
        return NoContent();
    });

    [HttpPost("api/security/role"), Authorize(Roles = "SuperAdmin")]
    public Task<IActionResult> SetRole([FromBody] RoleInput input, CancellationToken ct) => Run(async () =>
    {
        var user = await ManageableAsync(input.Id ?? "");
        var role = input.Role;
        if (role is not ("MailAdmin" or "Employee"))
            throw new InvalidOperationException("Vai trò không hợp lệ.");
        var current = await users.GetRolesAsync(user);
        if (!current.Contains(role))
            Seed.Ensure(await users.AddToRoleAsync(user, role));
        var previous = current.Where(x => x != role && x is "MailAdmin" or "Employee").ToArray();
        if (previous.Length > 0)
            Seed.Ensure(await users.RemoveFromRolesAsync(user, previous));
        Seed.Ensure(await users.UpdateSecurityStampAsync(user));
        await AuditAsync("role.updated", $"{user.Email} {role}", ct);
        return NoContent();
    });

    private async Task<MailUser> ManageableAsync(string id)
    {
        var user = await users.FindByIdAsync(id) ?? throw new InvalidOperationException("Không tìm thấy tài khoản.");
        if (id == users.GetUserId(User) || await users.IsInRoleAsync(user, "SuperAdmin") ||
            (!User.IsInRole("SuperAdmin") && (await users.IsInRoleAsync(user, "MailAdmin") ||
                (await users.GetClaimsAsync(user)).Any(x => x.Type == "permission" && Permissions.All.Contains(x.Value)))))
            throw new InvalidOperationException("Tài khoản quản trị được bảo vệ.");
        return user;
    }

    private static void Assign(MailUser user, AdminAccount input)
    {
        if (string.IsNullOrWhiteSpace(input.DisplayName) || input.DisplayName.Length > 120 ||
            input.Branch?.Length > 100 || input.Department?.Length > 100 || input.QuotaMiB is < 1 or > 1048576)
            throw new InvalidOperationException("Tên, đơn vị hoặc dung lượng không hợp lệ.");
        user.DisplayName = input.DisplayName.Trim();
        user.Branch = input.Branch?.Trim() ?? "";
        user.Department = input.Department?.Trim() ?? "";
        user.QuotaMiB = input.QuotaMiB;
    }

    private async Task SaveConfigurationAsync(string kind, string key, string value, CancellationToken ct)
    {
        if (value.Length > 2100)
            throw new InvalidOperationException("Giá trị quá dài.");
        var existing = await db.Settings.SingleOrDefaultAsync(x => x.OwnerId == "" && x.Kind == kind && x.Key == key, ct);
        if (existing is null)
            db.Settings.Add(new MailSetting { Kind = kind, Key = key, Value = value });
        else
            existing.Value = value;
        await db.SaveChangesAsync(ct);
    }

    private async Task AuditAsync(string action, string target, CancellationToken ct)
    {
        db.Audit.Add(new AuditEvent { Actor = User.Identity?.Name ?? "", Action = action, Target = target });
        await db.SaveChangesAsync(ct);
    }

    private static string Address(string? input)
    {
        var value = (input ?? "").Trim().ToLowerInvariant();
        if (value.Length > 254 || !AddressPattern().IsMatch(value) ||
            !MailboxAddress.TryParse(value, out var mailbox) || mailbox.Address != value)
            throw new InvalidOperationException("Địa chỉ email không hợp lệ.");
        Domain(value[(value.LastIndexOf('@') + 1)..]);
        return value;
    }

    private static string Domain(string? input)
    {
        var value = (input ?? "").Trim().ToLowerInvariant();
        if (value.Length > 253 || !DomainPattern().IsMatch(value) || Uri.CheckHostName(value) != UriHostNameType.Dns)
            throw new InvalidOperationException("Tên miền không hợp lệ.");
        return value;
    }

    [GeneratedRegex("^[a-z0-9][a-z0-9._+-]*@[a-z0-9.-]+$")]
    private static partial Regex AddressPattern();

    [GeneratedRegex("^(?:[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?\\.)+[a-z][a-z0-9-]{1,62}$")]
    private static partial Regex DomainPattern();

    private async Task<IActionResult> Run(Func<Task<IActionResult>> action)
    {
        try { return await action(); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
        catch (System.IO.InvalidDataException) { return BadRequest(new { error = "Tệp tải lên không hợp lệ." }); }
        catch (HttpRequestException) { return StatusCode(502, new { error = "Không kết nối được máy chủ." }); }
    }
}

public record AdminAccount(string? Email, string? DisplayName, string? Branch, string? Department, int QuotaMiB, string? Password);
public record AccountState(bool Disabled);
public record ConfigurationInput(string? Key, string? Value, string? Type);
public record GrantInput(string? Id, string? Permission, bool Grant);
public record RoleInput(string? Id, string? Role);
public record MailPolicyInput(string? Id, string? Action, string? Sender, int Limit, string? Frame);
