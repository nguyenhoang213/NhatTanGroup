using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NhatTanHRM.Migrations
{
    /// <inheritdoc />
    public partial class AddWorkspaceTaskMetadata : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CustomStatusId",
                table: "WorkTasks",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RequiredFieldIdsJson",
                table: "WorkTasks",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "WorkCustomFieldDefinitions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    WorkspaceId = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Type = table.Column<byte>(type: "tinyint", nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false),
                    DefaultValue = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    IsRequired = table.Column<bool>(type: "bit", nullable: false),
                    ShowInTable = table.Column<bool>(type: "bit", nullable: false),
                    AllowFilter = table.Column<bool>(type: "bit", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    IsArchived = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkCustomFieldDefinitions", x => x.Id);
                    table.CheckConstraint("CK_WorkCustomField_Type", "[Type] BETWEEN 1 AND 11");
                    table.CheckConstraint("CK_WorkCustomField_Version", "[Version] > 0");
                    table.ForeignKey(
                        name: "FK_WorkCustomFieldDefinitions_WorkWorkspaces_WorkspaceId",
                        column: x => x.WorkspaceId,
                        principalTable: "WorkWorkspaces",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkTaskDependencies",
                columns: table => new
                {
                    PredecessorId = table.Column<int>(type: "int", nullable: false),
                    SuccessorId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkTaskDependencies", x => new { x.PredecessorId, x.SuccessorId });
                    table.CheckConstraint("CK_WorkTaskDependency_Different", "[PredecessorId] <> [SuccessorId]");
                    table.ForeignKey(
                        name: "FK_WorkTaskDependencies_WorkTasks_PredecessorId",
                        column: x => x.PredecessorId,
                        principalTable: "WorkTasks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkTaskDependencies_WorkTasks_SuccessorId",
                        column: x => x.SuccessorId,
                        principalTable: "WorkTasks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkWorkspaceLabels",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    WorkspaceId = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Color = table.Column<string>(type: "nvarchar(7)", maxLength: 7, nullable: false),
                    IsArchived = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkWorkspaceLabels", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WorkWorkspaceLabels_WorkWorkspaces_WorkspaceId",
                        column: x => x.WorkspaceId,
                        principalTable: "WorkWorkspaces",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkWorkspacePriorities",
                columns: table => new
                {
                    WorkspaceId = table.Column<int>(type: "int", nullable: false),
                    Priority = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Color = table.Column<string>(type: "nvarchar(7)", maxLength: 7, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkWorkspacePriorities", x => new { x.WorkspaceId, x.Priority });
                    table.CheckConstraint("CK_WorkWorkspacePriority_Priority", "[Priority] BETWEEN 0 AND 3");
                    table.ForeignKey(
                        name: "FK_WorkWorkspacePriorities_WorkWorkspaces_WorkspaceId",
                        column: x => x.WorkspaceId,
                        principalTable: "WorkWorkspaces",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkWorkspaceStatuses",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    WorkspaceId = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Color = table.Column<string>(type: "nvarchar(7)", maxLength: 7, nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    IsArchived = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkWorkspaceStatuses", x => x.Id);
                    table.CheckConstraint("CK_WorkWorkspaceStatus_Status", "[Status] BETWEEN 0 AND 6");
                    table.ForeignKey(
                        name: "FK_WorkWorkspaceStatuses_WorkWorkspaces_WorkspaceId",
                        column: x => x.WorkspaceId,
                        principalTable: "WorkWorkspaces",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkCustomFieldOptions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FieldId = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    IsArchived = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkCustomFieldOptions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WorkCustomFieldOptions_WorkCustomFieldDefinitions_FieldId",
                        column: x => x.FieldId,
                        principalTable: "WorkCustomFieldDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkTaskFieldValues",
                columns: table => new
                {
                    WorkTaskId = table.Column<int>(type: "int", nullable: false),
                    FieldId = table.Column<int>(type: "int", nullable: false),
                    FieldVersion = table.Column<int>(type: "int", nullable: false),
                    TextValue = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    NumberValue = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    DateValue = table.Column<DateTime>(type: "datetime2", nullable: true),
                    BooleanValue = table.Column<bool>(type: "bit", nullable: true),
                    EmployeeId = table.Column<int>(type: "int", nullable: true),
                    OptionIdsJson = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkTaskFieldValues", x => new { x.WorkTaskId, x.FieldId });
                    table.CheckConstraint("CK_WorkTaskFieldValue_OneType", "(CASE WHEN [TextValue] IS NULL THEN 0 ELSE 1 END + CASE WHEN [NumberValue] IS NULL THEN 0 ELSE 1 END + CASE WHEN [DateValue] IS NULL THEN 0 ELSE 1 END + CASE WHEN [BooleanValue] IS NULL THEN 0 ELSE 1 END + CASE WHEN [EmployeeId] IS NULL THEN 0 ELSE 1 END + CASE WHEN [OptionIdsJson] IS NULL THEN 0 ELSE 1 END) <= 1");
                    table.ForeignKey(
                        name: "FK_WorkTaskFieldValues_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "Employees",
                        principalColumn: "EmployeeID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkTaskFieldValues_WorkCustomFieldDefinitions_FieldId",
                        column: x => x.FieldId,
                        principalTable: "WorkCustomFieldDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkTaskFieldValues_WorkTasks_WorkTaskId",
                        column: x => x.WorkTaskId,
                        principalTable: "WorkTasks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkTaskLabels",
                columns: table => new
                {
                    WorkTaskId = table.Column<int>(type: "int", nullable: false),
                    LabelId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkTaskLabels", x => new { x.WorkTaskId, x.LabelId });
                    table.ForeignKey(
                        name: "FK_WorkTaskLabels_WorkTasks_WorkTaskId",
                        column: x => x.WorkTaskId,
                        principalTable: "WorkTasks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkTaskLabels_WorkWorkspaceLabels_LabelId",
                        column: x => x.LabelId,
                        principalTable: "WorkWorkspaceLabels",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_WorkTasks_CustomStatusId",
                table: "WorkTasks",
                column: "CustomStatusId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkCustomFieldDefinitions_WorkspaceId_Name",
                table: "WorkCustomFieldDefinitions",
                columns: new[] { "WorkspaceId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkCustomFieldOptions_FieldId_Name",
                table: "WorkCustomFieldOptions",
                columns: new[] { "FieldId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkTaskDependencies_SuccessorId",
                table: "WorkTaskDependencies",
                column: "SuccessorId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkTaskFieldValues_EmployeeId",
                table: "WorkTaskFieldValues",
                column: "EmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkTaskFieldValues_FieldId",
                table: "WorkTaskFieldValues",
                column: "FieldId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkTaskLabels_LabelId",
                table: "WorkTaskLabels",
                column: "LabelId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkWorkspaceLabels_WorkspaceId_Name",
                table: "WorkWorkspaceLabels",
                columns: new[] { "WorkspaceId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkWorkspaceStatuses_WorkspaceId_Name",
                table: "WorkWorkspaceStatuses",
                columns: new[] { "WorkspaceId", "Name" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_WorkTasks_WorkWorkspaceStatuses_CustomStatusId",
                table: "WorkTasks",
                column: "CustomStatusId",
                principalTable: "WorkWorkspaceStatuses",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_WorkTasks_WorkWorkspaceStatuses_CustomStatusId",
                table: "WorkTasks");

            migrationBuilder.DropTable(
                name: "WorkCustomFieldOptions");

            migrationBuilder.DropTable(
                name: "WorkTaskDependencies");

            migrationBuilder.DropTable(
                name: "WorkTaskFieldValues");

            migrationBuilder.DropTable(
                name: "WorkTaskLabels");

            migrationBuilder.DropTable(
                name: "WorkWorkspacePriorities");

            migrationBuilder.DropTable(
                name: "WorkWorkspaceStatuses");

            migrationBuilder.DropTable(
                name: "WorkCustomFieldDefinitions");

            migrationBuilder.DropTable(
                name: "WorkWorkspaceLabels");

            migrationBuilder.DropIndex(
                name: "IX_WorkTasks_CustomStatusId",
                table: "WorkTasks");

            migrationBuilder.DropColumn(
                name: "CustomStatusId",
                table: "WorkTasks");

            migrationBuilder.DropColumn(
                name: "RequiredFieldIdsJson",
                table: "WorkTasks");
        }
    }
}
