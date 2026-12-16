using System.Globalization;
using Microsoft.EntityFrameworkCore;

namespace NhatTanHRM.Services;

public static class BusinessCodeGenerator
{
    // Dùng cho mọi mã nghiệp vụ mới: tiền tố cố định và số tăng dần có số 0 ở đầu.
    public static async Task<string> NextAsync(IQueryable<string> codes, string prefix, int digits = 5, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(prefix) || digits is < 1 or > 12)
            throw new ArgumentOutOfRangeException(nameof(prefix));

        var existing = await codes.Where(code => code.StartsWith(prefix)).ToListAsync(ct);
        long last = 0;
        foreach (var code in existing)
            if (code.Length > prefix.Length && long.TryParse(code.AsSpan(prefix.Length), NumberStyles.None,
                    CultureInfo.InvariantCulture, out var number) && number > last)
                last = number;

        return prefix + checked(last + 1).ToString($"D{digits}", CultureInfo.InvariantCulture);
    }
}
