using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace NhatTanHRM.Models;

public sealed class WorkShift
{
    public int Id { get; set; }
    [MaxLength(30)] public string Code { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public bool WasScheduled { get; set; }
    public string Configuration { get; set; } = "";
    public int WorkMinutes { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public List<WorkShiftBranch> Branches { get; set; } = [];
}

public sealed class WorkShiftBranch
{
    public int WorkShiftId { get; set; }
    public int BranchId { get; set; }
    public Branch Branch { get; set; } = null!;
}

public sealed record ShiftConfiguration(
    string Name, string? Description, string Color, decimal? WorkCredit,
    int LateMinutes, int EarlyMinutes, int CheckInBefore, int CheckInAfter,
    int CheckOutBefore, int CheckOutAfter, ShiftPeriod[] Periods,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool IsDispatch = false);

public sealed record ShiftPeriod(
    string Start, string End, int StartDay, int EndDay,
    bool CheckIn, bool CheckOut, ShiftBreak[] Breaks);

public sealed record ShiftBreak(string Start, string End, int StartDay, int EndDay, bool Paid);
