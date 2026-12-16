using System.ComponentModel.DataAnnotations;

namespace NhatTanHRM.Services.Biometrics;

public sealed class BiometricBulkForm
{
    [Range(0,int.MaxValue)] public int DeviceId {get;set;}
    public Guid ClientRequestId {get;set;}
    public bool Fingerprints {get;set;}=true;
    public bool Face {get;set;}=true;
    public bool Cards {get;set;}=true;
}
public sealed class BiometricBulkPlan
{
    public Guid? ConfirmationSourceBatchId {get;set;}
    public Guid? ConfirmationSourceOperationId {get;set;}
    public bool Fingerprints {get;set;}
    public bool Face {get;set;}
    public bool Cards {get;set;}
    public List<BiometricBulkJob> Jobs {get;set;}=[];
}
public sealed class BiometricBulkJob
{
    public int EmployeeId {get;set;}
    public string Kind {get;set;}="SyncUser";
    public int Slot {get;set;}
    public int Revision {get;set;}
    public long? CardId {get;set;}
    public Guid RequestId {get;set;}=Guid.NewGuid();
    public Guid? OperationId {get;set;}
    public bool ConfirmOverwrite {get;set;}
    public string State {get;set;}="Planned";
    public string Message {get;set;}="";
}
public sealed record BiometricBulkPage(int DeviceId,int EmployeeCount,int FingerprintCount,int FaceCount,int CardCount,BiometricDeviceView[] Devices,Guid[] ActiveBatches);
