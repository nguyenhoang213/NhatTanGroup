using System.Globalization;
using System.Text;
using NhatTanHRM.Models;

namespace NhatTanHRM.Services.Biometrics;

public static class BiometricIdentity
{
    public static string Normalize(string? value)
    {
        var text = (value ?? "").Replace('đ','d').Replace('Đ','D').Normalize(NormalizationForm.FormD);
        return string.Join(' ',new string(text.Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            .Select(c => char.IsLetterOrDigit(c) ? char.ToUpperInvariant(c) : ' ').ToArray())
            .Split(' ',StringSplitOptions.RemoveEmptyEntries));
    }
    public static bool TryId(string? code,out int id) => int.TryParse(code,NumberStyles.None,CultureInfo.InvariantCulture,out id) && id > 0;
    public static int NextId(IEnumerable<int> occupied)
    {
        var used=occupied.ToHashSet();var candidate=1;
        while(used.Contains(candidate))
        {
            if(candidate==int.MaxValue)throw new RequestRuleException("Không còn ID trống trong giới hạn thiết bị được hỗ trợ.");
            candidate++;
        }
        return candidate;
    }
    public static string Name(Employee employee)=>Name(employee.LastName+" "+employee.FirstName);
    public static string Name(string fullName)
    {
        var text=string.Join(' ',fullName.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries)).Normalize(NormalizationForm.FormC);
        var result=new StringBuilder();var bytes=0;
        // Keep complete Unicode scalars within older terminals' 32-byte UTF-8 limit.
        foreach(var rune in text.EnumerateRunes()){if(bytes+rune.Utf8SequenceLength>32)break;result.Append(rune.ToString());bytes+=rune.Utf8SequenceLength;}
        return result.ToString().TrimEnd();
    }
    public static string LegacyName(Employee employee)
    {var text=employee.EmployeeCode+" "+Normalize(employee.LastName+" "+employee.FirstName);return text[..Math.Min(32,text.Length)];}
    public static bool Owns(AttendanceDeviceEmployeeMapping binding,DeviceUser user)
        => TryId(user.Code,out var id) && id == binding.NumericId &&
            (Normalize(user.Name)==Normalize(binding.IdentityName) ||
             !string.IsNullOrWhiteSpace(binding.AcceptedLegacyName) && Normalize(user.Name)==Normalize(binding.AcceptedLegacyName));
}
