using System.Security.Cryptography;
using System.Text;

namespace NhatTanHRM.Services;

public static class AttendanceExplanationFingerprint
{
    public static string Of(string configuration) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(configuration)));
}
