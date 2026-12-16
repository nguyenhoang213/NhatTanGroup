namespace NhatTanHRM.Models.ViewModels;

public sealed record BranchEmployeeRow(int Id, string Code, string Name, string? Department,
    string? Position, string? Phone, bool Active, string? Avatar);

public sealed record BranchEmployeeWorkflow(int EmployeeId, string RequestTypeCode,
    IReadOnlyList<int> Level1, IReadOnlyList<int> Level2, string Source, bool Valid, bool BranchOnly);

public sealed class BranchWorkflowPanel
{
    public int BranchId { get; init; }
    public string RequestTypeCode { get; init; } = string.Empty;
    public IReadOnlyList<int> DefaultLevel1 { get; init; } = [];
    public IReadOnlyList<int> DefaultLevel2 { get; init; } = [];
    public IReadOnlyList<BranchEmployeeRow> Employees { get; init; } = [];
    public IReadOnlyDictionary<int, string> ApproverNames { get; init; } = new Dictionary<int, string>();
    public IReadOnlyDictionary<int, (int[] Level1, int[] Level2)> Overrides { get; init; } =
        new Dictionary<int, (int[], int[])>();
    public IReadOnlySet<int> InvalidEmployeeIds { get; init; } = new HashSet<int>();
    public IReadOnlyDictionary<int, string> Departments { get; init; } = new Dictionary<int, string>();
    public IReadOnlyDictionary<int, int?> EmployeeDepartments { get; init; } = new Dictionary<int, int?>();
    public IReadOnlyDictionary<int, (int[] Level1, int[] Level2)> DepartmentDefaults { get; init; } = new Dictionary<int, (int[], int[])>();
    public IReadOnlyList<string> DefaultRequestTypes { get; init; } = [];
    public IReadOnlyDictionary<int, string[]> DepartmentRequestTypes { get; init; } = new Dictionary<int, string[]>();
    public IReadOnlyDictionary<int, string[]> EmployeeRequestTypes { get; init; } = new Dictionary<int, string[]>();
    public IReadOnlyDictionary<int, string[]> EmployeeConfiguredRequestTypes { get; init; } = new Dictionary<int, string[]>();
    public bool CanEdit { get; init; }
    public bool AllRequestTypes { get; init; }
    public IReadOnlyDictionary<int, IReadOnlyList<BranchEmployeeWorkflow>> EmployeeWorkflows { get; init; } =
        new Dictionary<int, IReadOnlyList<BranchEmployeeWorkflow>>();
}
