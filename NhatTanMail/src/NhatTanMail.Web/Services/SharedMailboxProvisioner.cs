using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace NhatTanMail.Services;

public sealed class SharedMailboxProvisioner(MailcowApi server)
{
    public async Task ApplyAsync(string address, string members, CancellationToken ct)
    {
        var mailbox = await server.CallAsync("get/mailbox/" + Uri.EscapeDataString(address), null, ct);
        var exists = mailbox.ValueKind == JsonValueKind.Object && mailbox.TryGetProperty("username", out _);
        if (exists && (!mailbox.TryGetProperty("attributes", out var attributes) || attributes.ValueKind != JsonValueKind.Object ||
            !attributes.TryGetProperty("shared", out var flag) || flag.ToString() is not ("1" or "true" or "True")))
            throw new InvalidOperationException("Địa chỉ này thuộc một hộp thư cá nhân trên Mailcow.");
        var groups = await server.CallAsync("get/mailbox-group/all", null, ct);
        if (groups.ValueKind != JsonValueKind.Array)
            throw new InvalidOperationException("Mailcow chưa cung cấp API nhóm và ACL hộp thư dùng chung.");

        var separator = address.IndexOf('@');
        var domain = address[(separator + 1)..];
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(address)))[..16];
        var name = "NhatTanMail shared " + hash;
        var current = groups.EnumerateArray().FirstOrDefault(x =>
            x.TryGetProperty("name", out var value) && value.GetString() == name &&
            x.TryGetProperty("domain", out var groupDomain) && groupDomain.GetString() == domain &&
            x.TryGetProperty("description", out var description) && description.GetString() == address);
        if (!exists)
            await server.CallAsync("add/mailbox", new { local_part = address[..separator], domain, name = address,
                shared = 1, password = "", password2 = "", active = 1 }, ct);

        var grants = new[] { new { owner = address, rights = "read", subscribe = 1 } };
        var memberList = members.Split(',');
        if (current.ValueKind == JsonValueKind.Object && current.TryGetProperty("id", out var id))
            await server.CallAsync("edit/mailbox-group", new { items = new[] { id },
                attr = new { members = memberList, imap_grants = grants } }, ct);
        else
            await server.CallAsync("add/mailbox-group", new { domain, name, description = address,
                members = memberList, imap_grants = grants, active = 1 }, ct);
    }
}
