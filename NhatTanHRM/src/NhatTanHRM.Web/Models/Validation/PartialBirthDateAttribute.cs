using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text.RegularExpressions;

namespace NhatTanHRM.Models.Validation;

/// <summary>Optional birth date, retaining the precision actually supplied.</summary>
public sealed class PartialBirthDateAttribute : ValidationAttribute
{
    public PartialBirthDateAttribute() : base("Ngày sinh phải là năm (yyyy) hoặc ngày/tháng/năm hợp lệ (dd/MM/yyyy), không ở tương lai.") { }

    public override bool IsValid(object? value) => value is null || value is string text && TryNormalize(text, out _);

    public static bool TryNormalize(string? value, out string? normalized)
    {
        normalized = null;
        if (string.IsNullOrWhiteSpace(value)) return true;
        var text = value.Trim();
        if (Regex.IsMatch(text, @"^[0-9]{4}$") && int.TryParse(text, out var year) && year >= 1 && year <= DateTime.Today.Year)
        {
            normalized = text;
            return true;
        }
        if (DateOnly.TryParseExact(text, ["d/M/yyyy", "dd/MM/yyyy"], CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var date) && date <= DateOnly.FromDateTime(DateTime.Today))
        {
            normalized = date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
            return true;
        }
        return false;
    }
}
