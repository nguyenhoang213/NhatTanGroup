using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace NhatTanHRM.Models.ViewModels;

public sealed class AttendanceDeviceForm
{
    public int Id { get; set; }
    [Required, StringLength(32), RegularExpression("^[A-Z0-9_-]+$")]
    public string Code { get; set; } = "";
    [Required, StringLength(100)] public string Name { get; set; } = "";
    [StringLength(80)] public string? Model { get; set; }
    [StringLength(80)] public string? SerialNumber { get; set; }
    [StringLength(32)] public string? MacAddress { get; set; }
    [StringLength(45)] public string? IpAddress { get; set; }
    [StringLength(256)] public string? IsupDeviceId { get; set; }
    [StringLength(255)] public string? IsupKey { get; set; }
    public bool HasIsupKey { get; set; }
    [Range(1, int.MaxValue)] public int BranchId { get; set; }
    [Range(1, 525600)] public int SilenceMinutes { get; set; } = 60;
    public bool IsActive { get; set; } = true;
    [StringLength(500)] public string? Note { get; set; }
    public string? Version { get; set; }
}

public sealed class AttendanceMappingForm
{
    public int Id { get; set; }
    [Range(1, int.MaxValue)] public int EmployeeId { get; set; }
    [Required, StringLength(80)] public string DeviceEmployeeCode { get; set; } = "";
    public DateTime EffectiveFrom { get; set; } = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).Date;
    public DateTime? EffectiveTo { get; set; }
    public bool IsActive { get; set; } = true;
    public string? Version { get; set; }
}

public sealed record AttendanceMappingEmployeeRow(int EmployeeId, string EmployeeCode, string FullName,
    int? BranchId, string BranchName, string PositionName, int? MappingId, string? DeviceEmployeeCode,
    DateTimeOffset? EffectiveFrom, DateTimeOffset? EffectiveTo, string? Version);

public sealed record AttendanceMappingsPage(string? Keyword, int? BranchId,
    IReadOnlyList<AttendanceMappingEmployeeRow> Employees, SelectList Branches,
    IReadOnlyList<string> SuggestedCodes, bool CanEdit, bool CanReprocess);

public sealed class AttendanceFilter
{
    [StringLength(100)] public string? Keyword { get; set; }
    public int? BranchId { get; set; }
    public int? DepartmentId { get; set; }
    public int? DeviceId { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public AttendanceEventStatus? Status { get; set; }
    [Range(1, 100000)] public int Page { get; set; } = 1;
}

public sealed record AttendanceEventRow(long Id, string? Code, string? Employee, string? HomeBranch,
    string Branch, string Device, DateTimeOffset? Occurred, DateTimeOffset Received,
    string? DeviceCode, string? Method, AttendanceEventKind Kind, AttendanceEventStatus Status, string? ErrorReason);

public sealed record AttendanceEventsPage(AttendanceFilter Filter, IReadOnlyList<AttendanceEventRow> Rows,
    long Total, SelectList Branches, SelectList Departments, SelectList Devices)
{
    public const int PageSize = 50;
}
