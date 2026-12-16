using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NhatTanHRM.Migrations
{
    /// <inheritdoc />
    public partial class AllowSystemWorkflowReassignment : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<int>(
                name: "ActorEmployeeId",
                table: "ApprovalActionLogs",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("IF EXISTS (SELECT 1 FROM dbo.ApprovalActionLogs WHERE ActorEmployeeId IS NULL) THROW 51031, N'Không thể rollback khi đã có audit tài khoản hệ thống; cần phương án phục hồi được duyệt.', 1;");
            migrationBuilder.AlterColumn<int>(
                name: "ActorEmployeeId",
                table: "ApprovalActionLogs",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);
        }
    }
}
