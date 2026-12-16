using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanMail.Data;
using System.Security.Cryptography;
using System.Text;

namespace NhatTanMail.Controllers;

[Route("api/integration/v1")]
public sealed class IntegrationController(MailDb db, IConfiguration configuration) : Controller
{
    [HttpGet("directory")]
    public async Task<IActionResult> Directory(int page = 1, CancellationToken ct = default)
    {
        var configuredKey = configuration["Integration:DirectoryToken"];
        if (configuredKey is null || configuredKey.Length < 32)
            return NotFound();
        var header = Request.Headers.Authorization.ToString();
        if (!header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) || header.Length > 512 ||
            !CryptographicOperations.FixedTimeEquals(Hash(header[7..]), Hash(configuredKey)))
            return Unauthorized();

        const int size = 100;
        page = Math.Clamp(page, 1, 10000);
        var records = await db.Users.AsNoTracking().Where(x => !x.Disabled && x.Email != null)
            .OrderBy(x => x.NormalizedEmail).Skip((page - 1) * size).Take(size + 1)
            .Select(x => new DirectoryEntry(x.Id, x.Email!, x.DisplayName, x.Branch, x.Department)).ToListAsync(ct);
        return Json(new { page, more = records.Count > size, items = records.Take(size) });
    }

    private static byte[] Hash(string value) => SHA256.HashData(Encoding.UTF8.GetBytes(value));

    private sealed record DirectoryEntry(string Id, string Email, string Name, string Branch, string Department);
}
