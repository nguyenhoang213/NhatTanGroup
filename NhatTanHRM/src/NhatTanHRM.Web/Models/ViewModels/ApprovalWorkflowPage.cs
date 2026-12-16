namespace NhatTanHRM.Models.ViewModels;

public sealed record ApprovalWorkflowBranch(int Id, string Name);
public sealed record ApprovalWorkflowPage(IReadOnlyList<ApprovalWorkflowBranch> Branches, int? BranchId, string RequestType);
