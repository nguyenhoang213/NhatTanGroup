using NhatTanHRM.Models;

namespace NhatTanHRM.Services;

public static class BranchOrdering
{
    // Zero is reserved for rows inserted by older shared-database application versions.
    public static IOrderedQueryable<Branch> InDisplayOrder(this IQueryable<Branch> branches) =>
        branches.OrderBy(b => b.SortOrder <= 0 ? int.MaxValue : b.SortOrder).ThenBy(b => b.BranchId);
}
