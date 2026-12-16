using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using NhatTanHRM.Data;

namespace NhatTanHRM.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261201001000_AddSharedDataScopes")]
public sealed class AddSharedDataScopes : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable("RoleDataScopes", columns: table => new
        {
            RoleId = table.Column<string>(type: "nvarchar(450)", nullable: false),
            Kind = table.Column<byte>(type: "tinyint", nullable: false)
        }, constraints: table =>
        {
            table.PrimaryKey("PK_RoleDataScopes", row => row.RoleId);
            table.ForeignKey("FK_RoleDataScopes_AspNetRoles_RoleId", row => row.RoleId, "AspNetRoles", "Id", onDelete: ReferentialAction.Cascade);
        });
        migrationBuilder.CreateTable("UserDataScopes", columns: table => new
        {
            UserId = table.Column<string>(type: "nvarchar(450)", nullable: false),
            Kind = table.Column<byte>(type: "tinyint", nullable: false)
        }, constraints: table =>
        {
            table.PrimaryKey("PK_UserDataScopes", row => row.UserId);
            table.ForeignKey("FK_UserDataScopes_AspNetUsers_UserId", row => row.UserId, "AspNetUsers", "Id", onDelete: ReferentialAction.Cascade);
        });
        migrationBuilder.CreateTable("RoleDataScopeBranches", columns: table => new
        {
            RoleId = table.Column<string>(type: "nvarchar(450)", nullable: false),
            BranchId = table.Column<int>(type: "int", nullable: false)
        }, constraints: table =>
        {
            table.PrimaryKey("PK_RoleDataScopeBranches", row => new { row.RoleId, row.BranchId });
            table.ForeignKey("FK_RoleDataScopeBranches_RoleDataScopes_RoleId", row => row.RoleId, "RoleDataScopes", "RoleId", onDelete: ReferentialAction.Cascade);
            table.ForeignKey("FK_RoleDataScopeBranches_Branches_BranchId", row => row.BranchId, "Branches", "BranchId", onDelete: ReferentialAction.Restrict);
        });
        migrationBuilder.CreateTable("UserDataScopeBranches", columns: table => new
        {
            UserId = table.Column<string>(type: "nvarchar(450)", nullable: false),
            BranchId = table.Column<int>(type: "int", nullable: false)
        }, constraints: table =>
        {
            table.PrimaryKey("PK_UserDataScopeBranches", row => new { row.UserId, row.BranchId });
            table.ForeignKey("FK_UserDataScopeBranches_UserDataScopes_UserId", row => row.UserId, "UserDataScopes", "UserId", onDelete: ReferentialAction.Cascade);
            table.ForeignKey("FK_UserDataScopeBranches_Branches_BranchId", row => row.BranchId, "Branches", "BranchId", onDelete: ReferentialAction.Restrict);
        });
        migrationBuilder.CreateIndex("IX_RoleDataScopeBranches_BranchId", "RoleDataScopeBranches", "BranchId");
        migrationBuilder.CreateIndex("IX_UserDataScopeBranches_BranchId", "UserDataScopeBranches", "BranchId");
        // Convert only uniform legacy scopes. Mixed grants remain without a shared scope and therefore deny access until reviewed.
        migrationBuilder.Sql("""
INSERT INTO RoleDataScopes(RoleId, Kind)
SELECT RoleId, MIN(ScopeKind) FROM RolePermissions
GROUP BY RoleId HAVING MIN(ScopeKind) = MAX(ScopeKind) AND MIN(ScopeKind) IN (1,4);
""");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("RoleDataScopeBranches");
        migrationBuilder.DropTable("UserDataScopeBranches");
        migrationBuilder.DropTable("RoleDataScopes");
        migrationBuilder.DropTable("UserDataScopes");
    }
}
