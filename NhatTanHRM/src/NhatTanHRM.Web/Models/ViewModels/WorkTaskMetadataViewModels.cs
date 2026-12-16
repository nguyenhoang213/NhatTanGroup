using System.ComponentModel.DataAnnotations;

namespace NhatTanHRM.Models.ViewModels;

public sealed class WorkspaceMetadataModel
{
    public int WorkspaceId { get; set; }
    public string RowVersion { get; set; } = "";
    public string Kind { get; set; } = "status";
    public int Id { get; set; }
    [Required,MaxLength(80)] public string Name { get; set; } = "";
    [RegularExpression("^#[0-9A-Fa-f]{6}$")] public string Color { get; set; } = "#64748b";
    public WorkTaskStatus Status { get; set; }
    public WorkTaskPriority Priority { get; set; }
    public WorkCustomFieldType Type { get; set; } = WorkCustomFieldType.Text;
    public int FieldId { get; set; }
    [MaxLength(4000)] public string? DefaultValue { get; set; }
    public bool IsRequired { get; set; }
    public bool ShowInTable { get; set; }
    public bool AllowFilter { get; set; }
    public bool IsArchived { get; set; }
    [Range(0,100000)] public int SortOrder { get; set; }
}
public sealed class WorkTaskMetadataModel
{
    public int TaskId { get; set; }
    public string RowVersion { get; set; } = "";
    [MaxLength(100)] public int[] LabelIds { get; set; } = [];
    public Dictionary<int,string?> Values { get; set; } = [];
}
public sealed class WorkMetadataCatalog
{
    public int WorkspaceId { get; set; }
    public string WorkspaceName { get; set; } = "";
    public string RowVersion { get; set; } = "";
    public bool CanConfigure { get; set; }
    public List<WorkWorkspaceStatus> Statuses { get; set; } = [];
    public List<WorkWorkspacePriority> Priorities { get; set; } = [];
    public List<WorkWorkspaceLabel> Labels { get; set; } = [];
    public List<WorkCustomFieldDefinition> Fields { get; set; } = [];
}
public sealed record WorkDependencyItem(int Id,string Title,WorkTaskStatus Status,string RowVersion,bool Predecessor);
