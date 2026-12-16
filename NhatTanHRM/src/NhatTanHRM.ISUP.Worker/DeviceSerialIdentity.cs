namespace NhatTanHRM.ISUP.Worker;

// ISUP registration and deviceInfo may use either the full factory serial or
// its nine-character factory identifier. Never accept arbitrary suffix lengths.
public static class DeviceSerialIdentity
{
    public static string Describe(string? value)=>new string(Clean(value).Where(x=>!char.IsControl(x)).Take(64).ToArray());
    private static string Clean(string? value)=>(value??"").Trim('\0',' ','\r','\n','\t').ToUpperInvariant();
    private static bool Valid(string value)=>value.Length is >=9 and <=128&&value.All(x=>char.IsAsciiLetterOrDigit(x)||x=='-');
    private static bool Same(string a,string b)
    {
        if(!Valid(a)||!Valid(b))return false;
        if(a==b)return true;
        var shorter=a.Length<b.Length?a:b;var longer=a.Length<b.Length?b:a;
        return shorter.Length==9&&shorter.All(char.IsAsciiLetterOrDigit)&&longer.EndsWith(shorter,StringComparison.Ordinal);
    }
    public static bool Matches(string expected,string? sessionSerial,string? shortSerial,string observedSerial)
    {
        var registered=Clean(expected);var full=Clean(sessionSerial);var shortId=Clean(shortSerial);var observed=Clean(observedSerial);
        if(!Same(registered,observed)||!(Same(registered,full)||Same(registered,shortId))||!(Same(observed,full)||Same(observed,shortId)))return false;
        // Matching short suffixes cannot override contradictory full serials.
        return new[]{registered,full,shortId,observed}.Where(x=>x.Length>9).Distinct(StringComparer.Ordinal).Count()<=1;
    }
}
