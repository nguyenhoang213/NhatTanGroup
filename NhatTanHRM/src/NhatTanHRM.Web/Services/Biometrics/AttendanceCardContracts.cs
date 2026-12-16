using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace NhatTanHRM.Services.Biometrics;

public static class AttendanceCardNumbers
{
    public static string Normalize(string? number)
    {
        var value=(number??"").Trim().ToUpperInvariant();
        if(!Regex.IsMatch(value,"^[0-9A-Z]{1,32}$",RegexOptions.CultureInvariant))
            throw new RequestRuleException("Số thẻ chỉ gồm chữ cái/số, dài từ 1 đến 32 ký tự; giữ nguyên các số 0 ở đầu.");
        return value;
    }
    public static string Mask(string number)=>number.Length<=4?new string('•',number.Length):"•••• "+number[^4..];
    public static bool SameEmployee(string left,string right)=>BiometricIdentity.TryId(left,out var a)&&BiometricIdentity.TryId(right,out var b)&&a==b;
    public static bool Command(string kind)=>kind is "CardRead" or "CardSync" or "CardDelete";
}
public sealed record DeviceAttendanceCard([property:JsonIgnore]string Number,string EmployeeCode,string Type="normalCard")
{
    public override string ToString()=>"DeviceAttendanceCard (redacted)";
}
public sealed class SaveAttendanceCardForm
{
    [Range(1,int.MaxValue)] public int EmployeeId {get;set;}
    public Guid ClientRequestId {get;set;}
    [Required,MaxLength(64)] public string Number {get;set;}="";
    [MaxLength(200)] public string? Note {get;set;}
}
public sealed class AttendanceCardCommandForm
{
    [Range(1,int.MaxValue)] public int EmployeeId {get;set;}
    [Range(1,int.MaxValue)] public int DeviceId {get;set;}
    public long? CardId {get;set;}
    public int ExpectedRevision {get;set;}
    public Guid ClientRequestId {get;set;}
}
public sealed class DeleteAttendanceCardForm
{
    [Range(1,int.MaxValue)] public int EmployeeId {get;set;}
    public long CardId {get;set;}
    public int ExpectedRevision {get;set;}
    public Guid ClientRequestId {get;set;}
}
public sealed class AttendanceCardReadPlan
{
    public Dictionary<long,int> Versions {get;set;}=[];
    public List<AttendanceCardReadResult> Results {get;set;}=[];
}
public sealed record AttendanceCardReadResult(long? CardId,string DisplayNumber,string State,string Message);
