using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NhatTanHRM.Migrations
{
    /// <inheritdoc />
    public partial class AddStructuredTaskReports : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "MembersCanManageReportForms",
                table: "WorkWorkspaceSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "WorkTaskReportSchemas",
                columns: table => new
                {
                    WorkTaskId = table.Column<int>(type: "int", nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false),
                    SchemaJson = table.Column<string>(type: "nvarchar(max)", maxLength: 32768, nullable: false),
                    CreatedByEmployeeId = table.Column<int>(type: "int", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkTaskReportSchemas", x => x.WorkTaskId);
                    table.ForeignKey(
                        name: "FK_WorkTaskReportSchemas_Employees_CreatedByEmployeeId",
                        column: x => x.CreatedByEmployeeId,
                        principalTable: "Employees",
                        principalColumn: "EmployeeID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkTaskReportSchemas_WorkTasks_WorkTaskId",
                        column: x => x.WorkTaskId,
                        principalTable: "WorkTasks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "WorkTaskReportSubmissions",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    WorkTaskId = table.Column<int>(type: "int", nullable: false),
                    SchemaVersion = table.Column<int>(type: "int", nullable: false),
                    SchemaJson = table.Column<string>(type: "nvarchar(max)", maxLength: 32768, nullable: false),
                    ValuesJson = table.Column<string>(type: "nvarchar(max)", maxLength: 65536, nullable: false),
                    SubmittedByEmployeeId = table.Column<int>(type: "int", nullable: false),
                    SubmittedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkTaskReportSubmissions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WorkTaskReportSubmissions_Employees_SubmittedByEmployeeId",
                        column: x => x.SubmittedByEmployeeId,
                        principalTable: "Employees",
                        principalColumn: "EmployeeID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkTaskReportSubmissions_WorkTasks_WorkTaskId",
                        column: x => x.WorkTaskId,
                        principalTable: "WorkTasks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "AuthV2Permissions",
                columns: new[] { "Id", "ActionCode", "ActionType", "Category", "Code", "CodeNormalized", "DefaultEligible", "Description", "IsActive", "ModuleCode", "SortOrder" },
                values: new object[] { 175, "ManageReportForms", (byte)5, (byte)1, "PersonalWorkTasks.ManageReportForms", "PERSONALWORKTASKS.MANAGEREPORTFORMS", false, "PersonalWorkTasks.ManageReportForms (Cá nhân)", true, "PersonalWorkTasks", 175 });

            migrationBuilder.CreateIndex(
                name: "IX_WorkTaskReportSchemas_CreatedByEmployeeId",
                table: "WorkTaskReportSchemas",
                column: "CreatedByEmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkTaskReportSubmissions_SubmittedByEmployeeId",
                table: "WorkTaskReportSubmissions",
                column: "SubmittedByEmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkTaskReportSubmissions_WorkTaskId_Id",
                table: "WorkTaskReportSubmissions",
                columns: new[] { "WorkTaskId", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "WorkTaskReportSchemas");

            migrationBuilder.DropTable(
                name: "WorkTaskReportSubmissions");

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 175);

            migrationBuilder.DropColumn(
                name: "MembersCanManageReportForms",
                table: "WorkWorkspaceSettings");
        }
    }
}
