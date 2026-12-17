using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using NhatTanCard.Data;

namespace NhatTanCard.Services;

public static class DocumentNumbers
{
    public static string CompanyCode(int companyId, string companyName)
    {
        var name = new string(companyName.Normalize(NormalizationForm.FormD).Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
        return name.Contains("HOANGLONGPHAT") ? "HLP" : name.Contains("NHATTAN") ? "NT" : $"CT{companyId}";
    }
    // Call while holding the existing ledger transaction lock.
    public static async Task<string> Next(CardDb db, int companyId, bool? outgoing = null)
    {
        var company = await db.Companies.FindAsync(companyId) ?? throw new BusinessException("Công ty không tồn tại.");
        var prefix = CompanyCode(companyId, company.Name) + (outgoing.HasValue ? outgoing.Value ? "X" : "N" : "") + "-";
        var length = prefix.Length + 6;
        var numbers = await db.Documents.Where(x => x.CompanyId == companyId && x.Number.StartsWith(prefix) && x.Number.Length == length).Select(x => x.Number)
            .Concat(db.ElectronicDocuments.Where(x => x.CompanyId == companyId && x.Number.StartsWith(prefix) && x.Number.Length == length).Select(x => x.Number)).ToListAsync();
        var last = numbers.Select(x => int.TryParse(x[prefix.Length..], NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : 0).DefaultIfEmpty(0).Max();
        if (last >= 999999) throw new BusinessException("Dãy số phiếu của công ty đã hết. Liên hệ quản trị.");
        return prefix + (last + 1).ToString("D6", CultureInfo.InvariantCulture);
    }
}
