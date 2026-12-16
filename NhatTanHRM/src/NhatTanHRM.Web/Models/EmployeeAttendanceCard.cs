using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace NhatTanHRM.Models;

public sealed class EmployeeAttendanceCard
{
    public long Id {get;set;}
    public int EmployeeId {get;set;}
    [MaxLength(32),JsonIgnore] public string Number {get;set;}="";
    [MaxLength(200)] public string? Note {get;set;}
    public int Revision {get;set;}=1;
    public bool IsDeleted {get;set;}
    public bool DeletionRequested {get;set;}
    public DateTimeOffset RegisteredAt {get;set;}=DateTimeOffset.UtcNow;
    [MaxLength(450)] public string RegisteredBy {get;set;}="";
    [Timestamp] public byte[] RowVersion {get;set;}=[];
}

public sealed class AttendanceCardDeviceSync
{
    public long Id {get;set;}
    public long CardId {get;set;}
    public EmployeeAttendanceCard Card {get;set;}=null!;
    public int DeviceId {get;set;}
    [MaxLength(80)] public string DeviceEmployeeCode {get;set;}="";
    public int Revision {get;set;}
    [MaxLength(40)] public string State {get;set;}="Pending";
    [MaxLength(500)] public string Message {get;set;}="Chưa đồng bộ thẻ.";
    public DateTimeOffset? VerifiedAt {get;set;}
    [Timestamp] public byte[] RowVersion {get;set;}=[];
}
