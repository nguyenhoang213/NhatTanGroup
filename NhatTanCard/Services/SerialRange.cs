using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;

namespace NhatTanCard.Services;

public sealed class BusinessException(string message) : Exception(message);

public readonly record struct SerialRange
{
    public string Start { get; }
    public string End { get; }
    public int Width => Start.Length;
    public long Quantity { get; }

    public SerialRange(string? start, string? end)
    {
        Start = start?.Trim() ?? "";
        End = end?.Trim() ?? "";
        if (Start.Length is < 1 or > 38 || Start.Length != End.Length ||
            !Start.All(char.IsAsciiDigit) || !End.All(char.IsAsciiDigit))
            throw new BusinessException("Hai sêri phải gồm chữ số, cùng độ dài từ 1 đến 38.");
        var size = BigInteger.Parse(End, CultureInfo.InvariantCulture) - BigInteger.Parse(Start, CultureInfo.InvariantCulture) + 1;
        if (size < 1 || size > 1_000_000_000_000L)
            throw new BusinessException("Sêri đầu phải đứng trước sêri cuối, mỗi dải tối đa 1.000.000.000.000 thẻ.");
        Quantity = (long)size;
    }
    public static string Step(string value, int offset) => (BigInteger.Parse(value, CultureInfo.InvariantCulture) + offset)
        .ToString($"D{value.Length}", CultureInfo.InvariantCulture);
    public static int Compare(string a, string b) => string.CompareOrdinal(a, b);
    public SerialRange Intersect(SerialRange other) =>
        new(Compare(Start, other.Start) >= 0 ? Start : other.Start, Compare(End, other.End) <= 0 ? End : other.End);
    public IEnumerable<SerialRange> Remainder(SerialRange used)
    {
        if (Compare(Start, used.Start) < 0) yield return new(Start, Step(used.Start, -1));
        if (Compare(used.End, End) < 0) yield return new(Step(used.End, 1), End);
    }
}

public static class Money
{
    public static decimal Round(decimal amount) => decimal.Round(amount, 2, MidpointRounding.AwayFromZero);
    public static decimal Unit(int face, decimal rate) => face * (1 - rate / 100);
    public static bool ValidRate(decimal rate) => rate is >= 0 and <= 100 && decimal.Round(rate, 4) == rate;

    public static bool TryParseFace(string? input, out int face)
    {
        face = 0;
        var value = input?.Trim().Replace('\u00a0', ' ').Replace('\u202f', ' ') ?? "";
        if (!Regex.IsMatch(value, @"\A(?:[0-9]{1,9}|[0-9]{1,3}([,. ])[0-9]{3}(?:\1[0-9]{3})?)\z"))
            return false;
        return int.TryParse(value.Replace(",", "").Replace(".", "").Replace(" ", ""),
            NumberStyles.None, CultureInfo.InvariantCulture, out face) && face is >= 1 and <= 100_000_000;
    }
}

