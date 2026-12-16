using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Services;

namespace NhatTanHRM.Tests.Attendance;

internal static class BranchOrderingChecks
{
    public static void Run(Action<bool, string> check)
    {
        var branches = new[] { new Branch { BranchId = 4, BranchName = "A", SortOrder = 7 },
            new Branch { BranchId = 2, BranchName = "Z", SortOrder = 1 },
            new Branch { BranchId = 1, BranchName = "B", SortOrder = 1 },
            new Branch { BranchId = 3, BranchName = "C", SortOrder = 0 } };
        check(branches.AsQueryable().InDisplayOrder().Select(b => b.BranchId).SequenceEqual([1, 2, 4, 3]),
            "Branch order: numeric order, deterministic ties, legacy zero at end");
        var invalid = new Branch { SortOrder = -1 };
        var errors = new List<ValidationResult>();
        Validator.TryValidateProperty(invalid.SortOrder, new ValidationContext(invalid) { MemberName = nameof(Branch.SortOrder) }, errors);
        check(errors.Count > 0, "Branch order: reject nonpositive manual sort numbers");
        using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer("Server=localhost;Database=HRM_DB;Integrated Security=True;TrustServerCertificate=True").Options, new HttpContextAccessor());
        var sql = db.Branches.AsNoTracking().InDisplayOrder().Select(b => new { b.BranchId, b.BranchName }).ToQueryString();
        check(sql.Contains("ORDER BY") && sql.Contains("SortOrder") && sql.Contains("CASE"),
            "Branch order: SQL translation preserves numeric sorting without opening database");
    }
}
