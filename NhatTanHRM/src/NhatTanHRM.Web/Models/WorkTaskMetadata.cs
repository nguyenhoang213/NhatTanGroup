using System.ComponentModel.DataAnnotations;

namespace NhatTanHRM.Models;

public enum WorkCustomFieldType : byte { Text=1, LongText, Number, Money, Date, DateTime, Boolean, SingleSelect, MultiSelect, Employee, Url }

public sealed class WorkWorkspaceStatus
{
    public int Id { get; set; }
    public int WorkspaceId { get; set; }
    [MaxLength(80)] public string Name { get; set; } = "";
    [MaxLength(7)] public string Color { get; set; } = "#64748b";
    public WorkTaskStatus Status { get; set; }
    public int SortOrder { get; set; }
    public bool IsArchived { get; set; }
}
public sealed class WorkWorkspacePriority
{
    public int WorkspaceId { get; set; }
    public WorkTaskPriority Priority { get; set; }
    [MaxLength(80)] public string Name { get; set; } = "";
    [MaxLength(7)] public string Color { get; set; } = "#64748b";
}
public sealed class WorkWorkspaceLabel
{
    public int Id { get; set; }
    public int WorkspaceId { get; set; }
    [MaxLength(80)] public string Name { get; set; } = "";
    [MaxLength(7)] public string Color { get; set; } = "#64748b";
    public bool IsArchived { get; set; }
}
public sealed class WorkTaskLabel
{
    public int WorkTaskId { get; set; }
    public int LabelId { get; set; }
    public WorkWorkspaceLabel Label { get; set; } = null!;
    public WorkTask Task { get; set; } = null!;
}
public sealed class WorkCustomFieldDefinition
{
    public int Id { get; set; }
    public int WorkspaceId { get; set; }
    [MaxLength(80)] public string Name { get; set; } = "";
    public WorkCustomFieldType Type { get; set; }
    public int Version { get; set; } = 1;
    [MaxLength(4000)] public string? DefaultValue { get; set; }
    public bool IsRequired { get; set; }
    public bool ShowInTable { get; set; }
    public bool AllowFilter { get; set; }
    public int SortOrder { get; set; }
    public bool IsArchived { get; set; }
    public ICollection<WorkCustomFieldOption> Options { get; set; } = new List<WorkCustomFieldOption>();
}
public sealed class WorkCustomFieldOption
{
    public int Id { get; set; }
    public int FieldId { get; set; }
    [MaxLength(80)] public string Name { get; set; } = "";
    public int SortOrder { get; set; }
    public bool IsArchived { get; set; }
    public WorkCustomFieldDefinition Field { get; set; } = null!;
}
public sealed class WorkTaskFieldValue
{
    public int WorkTaskId { get; set; }
    public int FieldId { get; set; }
    public int FieldVersion { get; set; }
    [MaxLength(4000)] public string? TextValue { get; set; }
    public decimal? NumberValue { get; set; }
    public DateTime? DateValue { get; set; }
    public bool? BooleanValue { get; set; }
    public int? EmployeeId { get; set; }
    [MaxLength(2000)] public string? OptionIdsJson { get; set; }
    public WorkCustomFieldDefinition Field { get; set; } = null!;
    public WorkTask Task { get; set; } = null!;
}
public sealed class WorkTaskDependency
{
    public int PredecessorId { get; set; }
    public int SuccessorId { get; set; }
    public WorkTask Predecessor { get; set; } = null!;
    public WorkTask Successor { get; set; } = null!;
}
