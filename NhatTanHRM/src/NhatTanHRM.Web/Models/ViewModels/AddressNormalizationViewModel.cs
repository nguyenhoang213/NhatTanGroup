namespace NhatTanHRM.Models.ViewModels;

public sealed class AddressNormalizationSelection
{
    public int EmployeeId { get; set; }
    public string RowVersion { get; set; } = "";
    public bool Selected { get; set; }
}
public sealed record AddressNormalizationRow(int EmployeeId, string Code, string Name, string Branch,
    string CurrentPermanent, string CurrentTemporary, string? ProposedPermanent, string? ProposedTemporary,
    bool CanNormalize, string Message, string RowVersion);
public sealed record AddressNormalizationPage(IReadOnlyList<AddressNormalizationRow> Rows, int Page, int Total,
    int? BranchId, string Status, IReadOnlyList<Branch> Branches, string DataVersion);
