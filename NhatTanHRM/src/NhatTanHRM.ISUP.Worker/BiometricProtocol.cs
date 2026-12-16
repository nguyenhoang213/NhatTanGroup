using System.Security.Cryptography;
using System.Xml;

namespace NhatTanHRM.ISUP.Worker;

// This DTO deliberately cannot contain a template, image, raw response or arbitrary device message.
public sealed record BiometricReply(string Kind, bool? Supported = null, bool? ModelMatches = null,
    int? FingerMin = null, int? FingerMax = null, int? Quality = null, int TemplateBytes = 0,
    int? DeviceStatusCode = null);

public static class BiometricProtocol
{
    public const string DeviceId = "MCCTEST";
    public const string Model = "DS-K1T804AMF";
    public const string DeviceInfo = "/ISAPI/System/deviceInfo";
    public const string AccessCapabilities = "/ISAPI/AccessControl/capabilities";
    public const string CaptureCapabilities = "/ISAPI/AccessControl/CaptureFingerPrint/capabilities";
    public const string Capture = "/ISAPI/AccessControl/CaptureFingerPrint";

    public static bool ContainsTemplate(string payload) =>
        payload.Contains("fingerData", StringComparison.OrdinalIgnoreCase) ||
        payload.Contains("fingerPrintData", StringComparison.OrdinalIgnoreCase) ||
        payload.Contains("modelData", StringComparison.OrdinalIgnoreCase) ||
        payload.Contains("faceData", StringComparison.OrdinalIgnoreCase) ||
        payload.Contains("CaptureFingerPrint", StringComparison.OrdinalIgnoreCase);

    public static string CaptureBody(int fingerNo)
    {
        if (fingerNo is < 1 or > 10) throw new ArgumentOutOfRangeException(nameof(fingerNo));
        return $"<CaptureFingerPrintCond version=\"2.0\" xmlns=\"http://www.isapi.org/ver20/XMLSchema\"><fingerNo>{fingerNo}</fingerNo></CaptureFingerPrintCond>";
    }

    public static void ValidateRequest(string method, string path, string? body)
    {
        if (method == "GET" && body is null && path is DeviceInfo or AccessCapabilities or CaptureCapabilities) return;
        if (method == "POST" && path == Capture && Enumerable.Range(1, 10).Any(n => body == CaptureBody(n))) return;
        throw new ArgumentException("Command is outside the MCCTEST diagnostic allowlist.");
    }

    public static BiometricReply Parse(byte[] bytes, int count, string path)
    {
        // XML only, as documented for the terminal endpoint. Multipart/binary is rejected, never logged.
        var scratch = new byte[1024];
        try
        {
            using var stream = new MemoryStream(bytes, 0, count, writable: false);
            using var reader = XmlReader.Create(stream, new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null,
                MaxCharactersInDocument = 256 * 1024, IgnoreWhitespace = true
            });
            reader.MoveToContent();
            var root = reader.LocalName;
            if (root == "ResponseStatus")
            {
                int? status = null;
                while (reader.Read())
                    if (reader.NodeType == XmlNodeType.Element && reader.LocalName == "statusCode")
                    { status = reader.ReadElementContentAsInt(); break; }
                return new("DeviceRejected", DeviceStatusCode: status);
            }
            if ((path == DeviceInfo && root != "DeviceInfo") ||
                (path == AccessCapabilities && root is not ("AccessControl" or "AccessControlCap" or "AcsAbility")) ||
                (path is CaptureCapabilities or Capture && root != "CaptureFingerPrint"))
                return new("UnexpectedResponse");

            bool? supported = null, model = null;
            int? min = null, max = null, quality = null;
            var templateBytes = 0;
            // Use streaming Base64 decoding: never build a string containing the fingerprint template.
            while (!reader.EOF)
            {
                if (reader.NodeType != XmlNodeType.Element) { reader.Read(); continue; }
                switch (reader.LocalName)
                {
                    case "model" when path == DeviceInfo:
                        model = reader.ReadElementContentAsString().Trim() == Model;
                        break;
                    case "isSupportCaptureFingerPrint" when path == AccessCapabilities:
                        var flag = reader.ReadElementContentAsString().Trim();
                        supported = flag is "true" or "1" ? true : flag is "false" or "0" ? false : null;
                        break;
                    case "fingerNo" when path == CaptureCapabilities:
                        if (int.TryParse(reader.GetAttribute("min"), out var lo)) min = lo;
                        if (int.TryParse(reader.GetAttribute("max"), out var hi)) max = hi;
                        reader.Skip();
                        break;
                    case "fingerPrintQuality" when path == Capture:
                        var q = reader.ReadElementContentAsInt();
                        if (q is >= 1 and <= 100) quality = q;
                        break;
                    case "fingerData" when path == Capture:
                        int read;
                        while ((read = reader.ReadElementContentAsBase64(scratch, 0, scratch.Length)) > 0)
                        {
                            templateBytes = checked(templateBytes + read);
                            CryptographicOperations.ZeroMemory(scratch);
                        }
                        break;
                    default: reader.Read(); break;
                }
            }
            return new(path == Capture ? templateBytes > 0 ? "Collected" : "NoTemplate" : "Read",
                supported, model, min, max, quality, templateBytes);
        }
        catch (Exception error) when (error is XmlException or FormatException or OverflowException or InvalidOperationException)
        { return new("InvalidResponse"); }
        finally { CryptographicOperations.ZeroMemory(scratch); }
    }
}
