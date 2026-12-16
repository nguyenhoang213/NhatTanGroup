using System.ComponentModel.DataAnnotations;

namespace NhatTanHRM.Services.Biometrics;

public sealed class BiometricPullForm
{
    [Range(1,int.MaxValue)] public int EmployeeId {get;set;}
    [Range(1,int.MaxValue)] public int DeviceId {get;set;}
    public Guid ClientRequestId {get;set;}
    public bool Fingerprints {get;set;}=true;
    public bool Face {get;set;}=true;
    public bool ConfirmOverwrite {get;set;}
    public int[]? Slots {get;set;}
}
public sealed class BiometricImportSelection
{
    [Required,MaxLength(80)] public string Code {get;set;}="";
    // -1 creates a reviewed new employee, positive values bind to an existing one.
    public int EmployeeId {get;set;}
    [MaxLength(101)] public string? FullName {get;set;}
    public bool ConfirmIdentity {get;set;}
}
public sealed class BiometricImportForm
{
    public Guid InventoryId {get;set;}
    public bool Fingerprints {get;set;}=true;
    public bool Face {get;set;}=true;
    public bool ConfirmOverwrite {get;set;}
    public List<BiometricImportSelection> People {get;set;}=[];
}
public sealed record BiometricImportPage(int EmployeeId,int? DeviceId,bool CanImportAll,bool CanCreate,
    BiometricImportEmployee[] Employees,BiometricDeviceView[] Devices);
public sealed record BiometricImportEmployee(int Id,string Code,string Name);
public sealed record BiometricInventoryPerson(string Code,string Name,int? EmployeeId,string Message,bool CanCreate,bool RequiresConfirmation=false);
public sealed class BiometricInventory
{
    public DeviceUser[] Users {get;set;}=[];
}
public sealed class BiometricPullPlan
{
    public Guid? InventoryId {get;set;}
    public Dictionary<int,int> ExpectedRevisions {get;set;}=[];
    public Dictionary<int,int> ExpectedStoredRevisions {get;set;}=[];
    public Dictionary<int,BiometricPullResult> Results {get;set;}=[];
}
public sealed record BiometricPullResult(int Slot,string State,string Message);
