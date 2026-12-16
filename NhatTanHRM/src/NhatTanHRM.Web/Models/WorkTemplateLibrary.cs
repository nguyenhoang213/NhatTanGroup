using System.ComponentModel.DataAnnotations;

namespace NhatTanHRM.Models;

public enum WorkLibraryKind : byte { Task=1, Report=2 }
public enum WorkLibraryScope : byte { Personal=1, Workspace=2, System=3 }
public enum WorkAssigneeMode : byte { Fixed=1, User=2, Parent=3, OnUse=4 }
public enum WorkReportInputSource { Manual=0, Aggregate=1 }
public enum WorkReportSourceScope { Children=0, Leaves=1, Selected=2 }
public enum WorkReportSourceCondition { Submitted=0, Accepted=1 }

public sealed class WorkLibraryTemplate
{
    public int Id { get; set; }
    public WorkLibraryKind Kind { get; set; }
    public WorkLibraryScope Scope { get; set; }
    public int? WorkspaceId { get; set; }
    public int OwnerEmployeeId { get; set; }
    [MaxLength(450)] public string OwnerUserId { get; set; }="";
    [MaxLength(120)] public string Name { get; set; }="";
    [MaxLength(4000)] public string? Description { get; set; }
    [MaxLength(80)] public string? Category { get; set; }
    public int CurrentVersion { get; set; }=1;
    public Guid CreationKey { get; set; }
    public bool IsArchived { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime CreatedAtUtc { get; set; }=DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; }=DateTime.UtcNow;
    public byte[] RowVersion { get; set; }=[];
}
public sealed class WorkLibraryVersion
{
    public long Id { get; set; }
    public int TemplateId { get; set; }
    public WorkLibraryTemplate Template { get; set; }=null!;
    public int Version { get; set; }
    [MaxLength(1048576)] public string SnapshotJson { get; set; }="";
    public int ActorEmployeeId { get; set; }
    public DateTime CreatedAtUtc { get; set; }=DateTime.UtcNow;
}
public sealed class WorkLibraryUsage
{
    public long Id { get; set; }
    public int TemplateId { get; set; }
    public int Version { get; set; }
    public int ActorEmployeeId { get; set; }
    public Guid RequestId { get; set; }
    public int? RootTaskId { get; set; }
    public int? ScheduleId { get; set; }
    [MaxLength(32)] public string Action { get; set; }="Use";
    public DateTime CreatedAtUtc { get; set; }=DateTime.UtcNow;
}
public sealed class WorkLibraryDocument
{
    public long Id { get; set; }
    public int TemplateId { get; set; }
    [MaxLength(255)] public string OriginalName { get; set; }="";
    [MaxLength(80)] public string StoredName { get; set; }="";
    public long Size { get; set; }
}
