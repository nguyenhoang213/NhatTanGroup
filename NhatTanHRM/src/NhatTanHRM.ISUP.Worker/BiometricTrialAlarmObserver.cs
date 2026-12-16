using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace NhatTanHRM.ISUP.Worker;

// Isolated trials observe the chosen employee's event metadata without persisting attendance rows.
public sealed class BiometricTrialAlarmObserver(IOptions<IsupOptions> options,AttendanceAlarmQueue queue,
    DeviceSessionManager sessions,ILogger<BiometricTrialAlarmObserver> logger):BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if(!options.Value.BiometricsOnly)return;
        try
        {
            await foreach(var raw in queue.Events.Reader.ReadAllAsync(ct))
            {
                try
                {
                    var alarm=AttendanceAlarmParser.Parse(raw.Payload);
                    if(alarm==null||alarm.EmployeeCode!=options.Value.BiometricTrialEmployeeCode)continue;
                    var device=sessions.FindOnlineDeviceIdBySerial(raw.Serial);
                    if(device==null||!options.Value.BiometricAllowedDevices.Contains(device,StringComparer.Ordinal))continue;
                    var method=alarm.Method is "face" or "fingerPrint" or "fingerprint" or "fp" or "card" or "fingerPrintOrCard" or "faceOrFpOrCardOrPw"?alarm.Method:"OtherOrNotProvided";
                    logger.LogInformation("ISUP trial event: device={Device}, employeeCode={EmployeeCode}, occurredAt={At}, reportedMethod={Method}",
                        device,alarm.EmployeeCode,alarm.OccurredAt,method);
                }
                catch(Exception e)when(e is System.Xml.XmlException or System.Text.Json.JsonException)
                {/* Malformed event bodies are not logged. */}
            }
        }
        catch(OperationCanceledException)when(ct.IsCancellationRequested){}
    }
}
