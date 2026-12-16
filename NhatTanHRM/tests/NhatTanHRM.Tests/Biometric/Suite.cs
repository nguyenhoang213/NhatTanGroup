using System.Text;
using System.Text.Json;
using NhatTanHRM.ISUP.Worker;

namespace NhatTanHRM.Tests.Biometric;

internal static class Suite
{
    public static async Task RunAsync(string[] args)
    {


var checks = 0;
void Check(bool ok, string name) { if (!ok) throw new Exception(name); checks++; Console.WriteLine("PASS " + name); }
BiometricReply Parse(string xml, string path) { var bytes = Encoding.UTF8.GetBytes(xml); return BiometricProtocol.Parse(bytes, bytes.Length, path); }
void Reject(Action action, string name)
{
    try { action(); throw new Exception("Unexpected acceptance: " + name); }
    catch (ArgumentException) { Check(true, name); }
}

Check(!new IsupOptions().BiometricTestEnabled, "Diagnostic channel is off by default");
var addresses=new IsupOptions{AdvertisedAddress="203.0.113.10",DeviceAdvertisedAddresses=new(){{"MCCTEST","192.168.1.100"}}};
Check(addresses.AdvertisedAddressFor("MCCTEST")=="192.168.1.100"&&addresses.AdvertisedAddressFor("BRANCH")=="203.0.113.10","A device LAN override leaves remote branch addresses unchanged");
addresses.DeviceAdvertisedAddresses["MCCTEST"]="127.0.0.1";
try{addresses.AdvertisedAddressFor("MCCTEST");throw new Exception("Invalid local target accepted");}catch(InvalidOperationException){Check(true,"Loopback ISUP advertisement is rejected");}
Check(BiometricProtocol.ContainsTemplate("{\"fingerData\":\"AQIDBA==\"}"), "Biometric Alarm payload excluded from attendance spool");
Check(!BiometricProtocol.ContainsTemplate("{\"AcsEvent\":{\"employeeNoString\":\"synthetic\",\"fingerPrintNo\":1}}"), "Fingerprint attendance event is preserved");
Check(BiometricProtocol.DeviceId == "MCCTEST", "Target is fixed to MCCTEST");
foreach (var path in new[] { BiometricProtocol.DeviceInfo, BiometricProtocol.AccessCapabilities, BiometricProtocol.CaptureCapabilities })
    BiometricProtocol.ValidateRequest("GET", path, null);
Reject(() => BiometricProtocol.ValidateRequest("DELETE", BiometricProtocol.Capture, null), "Unverified device cancellation endpoint is blocked");
Reject(() => BiometricProtocol.ValidateRequest("POST", "/ISAPI/AccessControl/FingerPrintDownload?format=json", "{}"), "Fingerprint enrollment/write is blocked");
Reject(() => BiometricProtocol.ValidateRequest("PUT", "/ISAPI/AccessControl/UserInfo/Record?format=json", "{}"), "Employee writes are blocked");
Reject(() => BiometricProtocol.ValidateRequest("GET", BiometricProtocol.DeviceInfo + "\r\n", null), "Request injection is blocked");
Reject(() => BiometricProtocol.CaptureBody(0), "Invalid finger rejected");
Reject(() => BiometricProtocol.ValidateRequest("POST", BiometricProtocol.Capture, "<CaptureFingerPrintCond><employeeNo>private</employeeNo></CaptureFingerPrintCond>"), "Arbitrary bodies cannot be sent");
BiometricProtocol.ValidateRequest("POST", BiometricProtocol.Capture, BiometricProtocol.CaptureBody(1));
Check(Parse("<DeviceInfo><model>DS-K1T804AMF</model></DeviceInfo>", BiometricProtocol.DeviceInfo).ModelMatches == true, "Correct model recognized");
Check(Parse("<DeviceInfo><model>OTHER</model></DeviceInfo>", BiometricProtocol.DeviceInfo).ModelMatches == false, "Wrong model blocked");
Check(Parse("<AccessControlCap><isSupportCaptureFingerPrint>true</isSupportCaptureFingerPrint></AccessControlCap>", BiometricProtocol.AccessCapabilities).Supported == true, "Capture support flag parsed");
Check(Parse("<AccessControl><isSupportCaptureFingerPrint>false</isSupportCaptureFingerPrint></AccessControl>", BiometricProtocol.AccessCapabilities).Supported == false, "Negative capability preserved");
Check(Parse("<AccessControl/>", BiometricProtocol.AccessCapabilities).Supported is null, "Absent capability remains unverified");
var cap = Parse("<CaptureFingerPrint><CaptureFingerPrintCond><fingerNo min=\"1\" max=\"10\">1</fingerNo></CaptureFingerPrintCond></CaptureFingerPrint>", BiometricProtocol.CaptureCapabilities);
Check(cap.FingerMin == 1 && cap.FingerMax == 10 && cap.TemplateBytes == 0, "Capability ranges are metadata only");
var captured = Parse("<CaptureFingerPrint xmlns=\"http://www.isapi.org/ver20/XMLSchema\"><fingerData>AQIDBA==</fingerData><fingerNo>1</fingerNo><fingerPrintQuality>72</fingerPrintQuality></CaptureFingerPrint>", BiometricProtocol.Capture);
Check(captured.Kind == "Collected" && captured.TemplateBytes == 4 && captured.Quality == 72, "Synthetic Base64 decoded size and quality parsed");
Check(!JsonSerializer.Serialize(captured).Contains("AQIDBA"), "Serialized response cannot contain the template");
Check(Parse("<CaptureFingerPrint><fingerPrintQuality>999</fingerPrintQuality></CaptureFingerPrint>", BiometricProtocol.Capture).Quality is null, "Out-of-range quality not reported");
Check(Parse("<CaptureFingerPrint><fingerData>not base64!</fingerData></CaptureFingerPrint>", BiometricProtocol.Capture).Kind == "InvalidResponse", "Malformed template rejected without leaking response");
Check(Parse("<ResponseStatus><statusCode>4</statusCode><statusString>PRIVATE</statusString></ResponseStatus>", BiometricProtocol.Capture).DeviceStatusCode == 4, "Only numeric device error is exposed");
Check(Parse("<!DOCTYPE x [<!ENTITY e SYSTEM 'file:///private'>]><CaptureFingerPrint>&e;</CaptureFingerPrint>", BiometricProtocol.Capture).Kind == "InvalidResponse", "XML external entities blocked");
Check(Parse("--boundary\r\nPRIVATE", BiometricProtocol.Capture).Kind == "InvalidResponse", "Unsupported multipart response safely rejected");
var sessions = new DeviceSessionManager();
sessions.Online("MCCTEST", 1, null);
// Find a device that shared the original 64-stripe SDK gate: a capture must not block it.
var collision = Enumerable.Range(0, 10000).Select(n => "OTHER" + n).First(id =>
    (uint)StringComparer.Ordinal.GetHashCode(id) % 64 == (uint)StringComparer.Ordinal.GetHashCode("MCCTEST") % 64);
sessions.Online(collision, 2, null);
using var entered = new ManualResetEventSlim();
using var release = new ManualResetEventSlim();
var first = Task.Run(() => sessions.WithOnline("MCCTEST", _ => { entered.Set(); release.Wait(); return 1; }));
Check(entered.Wait(3000), "Capture acquires target session gate");
try
{
    var other = Task.Run(() => sessions.WithOnline(collision, _ => 2));
    Check(await other.WaitAsync(TimeSpan.FromSeconds(3)) == 2, "Other device runs independently even on previous hash collision");
    using var ct = new CancellationTokenSource(100);
    try { sessions.WithOnline("MCCTEST", _ => 0, ct.Token); throw new Exception("Queue cancellation failed"); }
    catch (OperationCanceledException) { Check(true, "Cancellation interrupts queued SDK request"); }
    var queued = Task.Run(() => sessions.WithOnline("MCCTEST", _ => 0));
    await Task.Delay(100);
    sessions.Online("MCCTEST", 3, null);
    release.Set();
    try { await queued; throw new Exception("Stale session used"); }
    catch (InvalidOperationException) { Check(true, "Reconnected device invalidates a queued stale request"); }
}
finally { release.Set(); await first; }
CmsDisconnectChecks.Run(Check);
Console.WriteLine($"PASS {checks} biometric safety checks; synthetic buffers only, no SDK/host/database started.");
await BiometricWorkflowChecks.Run(Check);
await DeviceIdentityChecks.Run(Check);
await BiometricImportChecks.Run(Check);
await AttendanceCardChecks.Run(Check);
await BiometricBulkChecks.Run(Check);
await BiometricBulkOverwriteChecks.Run(Check);
await FaceImageTransferChecks.Run(Check);
await BiometricCommonIdentityChecks.Run(Check);
await BiometricTestResetChecks.Run(Check);
await BiometricDistributionChecks.Run(Check);
await DeviceUserReplacementChecks.Run(Check);
DeviceSerialIdentityChecks.Run(Check);
Console.WriteLine($"PASS {checks} total biometric checks.");

    }
}

