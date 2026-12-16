using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NhatTanHRM.Migrations
{
    /// <inheritdoc />
    public partial class AddSystemWorkAssignments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<int>(
                name: "CreatedByEmployeeId",
                table: "WorkTasks",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddColumn<string>(
                name: "CreatedByUserId",
                table: "WorkTasks",
                type: "nvarchar(450)",
                maxLength: 450,
                nullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "ActorEmployeeId",
                table: "WorkTaskHistories",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddColumn<string>(
                name: "ActorUserId",
                table: "WorkTaskHistories",
                type: "nvarchar(450)",
                maxLength: 450,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("IF EXISTS(SELECT 1 FROM WorkTasks WHERE CreatedByEmployeeId IS NULL) OR EXISTS(SELECT 1 FROM WorkTaskHistories WHERE ActorEmployeeId IS NULL) THROW 51111, N'Không thể bỏ hỗ trợ người giao hệ thống khi đã có dữ liệu. Giữ dữ liệu và cập nhật mã theo hướng tiến.', 1;");
            migrationBuilder.DropColumn(
                name: "CreatedByUserId",
                table: "WorkTasks");

            migrationBuilder.DropColumn(
                name: "ActorUserId",
                table: "WorkTaskHistories");

            migrationBuilder.AlterColumn<int>(
                name: "CreatedByEmployeeId",
                table: "WorkTasks",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "ActorEmployeeId",
                table: "WorkTaskHistories",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);
        }
    }
}
