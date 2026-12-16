using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NhatTanHRM.Migrations
{
    /// <inheritdoc />
    public partial class AddApprovalWorkflows : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                INSERT INTO dbo.Permissions (Code, ModuleCode, ActionCode, ActionType, SortOrder, ModuleName, Name, Description, DisplayOrder, IsActive)
                SELECT source.Code, N'ApprovalWorkflows', source.ActionCode, N'Custom', source.SortOrder,
                       N'Quy trình duyệt', source.Name, source.Name, source.SortOrder, 1
                FROM (VALUES
                    (N'ApprovalWorkflows.View', N'View', N'Xem quy trình duyệt', 100),
                    (N'ApprovalWorkflows.Edit', N'Edit', N'Cấu hình quy trình duyệt', 110),
                    (N'ApprovalWorkflows.Reassign', N'Reassign', N'Chuyển người duyệt', 120)
                ) AS source(Code, ActionCode, Name, SortOrder)
                WHERE NOT EXISTS (SELECT 1 FROM dbo.Permissions existing WHERE existing.Code = source.Code);
                """);
            migrationBuilder.CreateTable(
                name: "ApprovalWorkflows",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RequestTypeCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    BranchId = table.Column<int>(type: "int", nullable: false),
                    EmployeeId = table.Column<int>(type: "int", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApprovalWorkflows", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ApprovalWorkflows_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "BranchId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ApprovalWorkflows_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "Employees",
                        principalColumn: "EmployeeID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ApprovalInstances",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    WorkflowId = table.Column<long>(type: "bigint", nullable: false),
                    RequestTypeCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    WorkRequestId = table.Column<int>(type: "int", nullable: true),
                    EmployeeChangeRequestId = table.Column<int>(type: "int", nullable: true),
                    RequesterEmployeeId = table.Column<int>(type: "int", nullable: false),
                    BranchId = table.Column<int>(type: "int", nullable: false),
                    DepartmentId = table.Column<int>(type: "int", nullable: true),
                    CurrentStep = table.Column<byte>(type: "tinyint", nullable: false),
                    TotalSteps = table.Column<byte>(type: "tinyint", nullable: false),
                    Status = table.Column<byte>(type: "tinyint", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CompletedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApprovalInstances", x => x.Id);
                    table.CheckConstraint("CK_ApprovalInstance_Request", "([WorkRequestId] IS NOT NULL AND [EmployeeChangeRequestId] IS NULL) OR ([WorkRequestId] IS NULL AND [EmployeeChangeRequestId] IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_ApprovalInstances_ApprovalWorkflows_WorkflowId",
                        column: x => x.WorkflowId,
                        principalTable: "ApprovalWorkflows",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ApprovalInstances_EmployeeChangeRequests_EmployeeChangeRequestId",
                        column: x => x.EmployeeChangeRequestId,
                        principalTable: "EmployeeChangeRequests",
                        principalColumn: "RequestID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ApprovalInstances_Employees_RequesterEmployeeId",
                        column: x => x.RequesterEmployeeId,
                        principalTable: "Employees",
                        principalColumn: "EmployeeID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ApprovalInstances_WorkRequests_WorkRequestId",
                        column: x => x.WorkRequestId,
                        principalTable: "WorkRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ApprovalWorkflowStep",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    WorkflowId = table.Column<long>(type: "bigint", nullable: false),
                    StepOrder = table.Column<byte>(type: "tinyint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApprovalWorkflowStep", x => x.Id);
                    table.CheckConstraint("CK_ApprovalWorkflowStep_Order", "[StepOrder] IN (1, 2)");
                    table.ForeignKey(
                        name: "FK_ApprovalWorkflowStep_ApprovalWorkflows_WorkflowId",
                        column: x => x.WorkflowId,
                        principalTable: "ApprovalWorkflows",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ApprovalActionLogs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    InstanceId = table.Column<long>(type: "bigint", nullable: false),
                    StepOrder = table.Column<byte>(type: "tinyint", nullable: false),
                    Action = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    ActorUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    ActorEmployeeId = table.Column<int>(type: "int", nullable: false),
                    PreviousStatus = table.Column<byte>(type: "tinyint", nullable: false),
                    NewStatus = table.Column<byte>(type: "tinyint", nullable: false),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApprovalActionLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ApprovalActionLogs_ApprovalInstances_InstanceId",
                        column: x => x.InstanceId,
                        principalTable: "ApprovalInstances",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ApprovalInstanceStep",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    InstanceId = table.Column<long>(type: "bigint", nullable: false),
                    StepOrder = table.Column<byte>(type: "tinyint", nullable: false),
                    Status = table.Column<byte>(type: "tinyint", nullable: false),
                    ActivatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CompletedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ProcessedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ProcessedByEmployeeId = table.Column<int>(type: "int", nullable: true),
                    ReviewNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApprovalInstanceStep", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ApprovalInstanceStep_ApprovalInstances_InstanceId",
                        column: x => x.InstanceId,
                        principalTable: "ApprovalInstances",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ApprovalWorkflowApprover",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    WorkflowStepId = table.Column<long>(type: "bigint", nullable: false),
                    EmployeeId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApprovalWorkflowApprover", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ApprovalWorkflowApprover_ApprovalWorkflowStep_WorkflowStepId",
                        column: x => x.WorkflowStepId,
                        principalTable: "ApprovalWorkflowStep",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ApprovalWorkflowApprover_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "Employees",
                        principalColumn: "EmployeeID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ApprovalInstanceApprover",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    InstanceStepId = table.Column<long>(type: "bigint", nullable: false),
                    EmployeeId = table.Column<int>(type: "int", nullable: false),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApprovalInstanceApprover", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ApprovalInstanceApprover_ApprovalInstanceStep_InstanceStepId",
                        column: x => x.InstanceStepId,
                        principalTable: "ApprovalInstanceStep",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ApprovalInstanceApprover_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "Employees",
                        principalColumn: "EmployeeID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalActionLogs_InstanceId_CreatedAt",
                table: "ApprovalActionLogs",
                columns: new[] { "InstanceId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalInstanceApprover_EmployeeId",
                table: "ApprovalInstanceApprover",
                column: "EmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalInstanceApprover_InstanceStepId_EmployeeId",
                table: "ApprovalInstanceApprover",
                columns: new[] { "InstanceStepId", "EmployeeId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalInstanceApprover_UserId_InstanceStepId",
                table: "ApprovalInstanceApprover",
                columns: new[] { "UserId", "InstanceStepId" });

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalInstances_EmployeeChangeRequestId",
                table: "ApprovalInstances",
                column: "EmployeeChangeRequestId",
                unique: true,
                filter: "[EmployeeChangeRequestId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalInstances_RequesterEmployeeId",
                table: "ApprovalInstances",
                column: "RequesterEmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalInstances_Status_CurrentStep_BranchId",
                table: "ApprovalInstances",
                columns: new[] { "Status", "CurrentStep", "BranchId" });

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalInstances_WorkflowId",
                table: "ApprovalInstances",
                column: "WorkflowId");

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalInstances_WorkRequestId",
                table: "ApprovalInstances",
                column: "WorkRequestId",
                unique: true,
                filter: "[WorkRequestId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalInstanceStep_InstanceId_StepOrder",
                table: "ApprovalInstanceStep",
                columns: new[] { "InstanceId", "StepOrder" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalWorkflowApprover_EmployeeId",
                table: "ApprovalWorkflowApprover",
                column: "EmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalWorkflowApprover_WorkflowStepId_EmployeeId",
                table: "ApprovalWorkflowApprover",
                columns: new[] { "WorkflowStepId", "EmployeeId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalWorkflows_BranchId_RequestTypeCode",
                table: "ApprovalWorkflows",
                columns: new[] { "BranchId", "RequestTypeCode" },
                unique: true,
                filter: "[EmployeeId] IS NULL AND [IsActive] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalWorkflows_BranchId_RequestTypeCode_EmployeeId",
                table: "ApprovalWorkflows",
                columns: new[] { "BranchId", "RequestTypeCode", "EmployeeId" },
                unique: true,
                filter: "[EmployeeId] IS NOT NULL AND [IsActive] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalWorkflows_EmployeeId",
                table: "ApprovalWorkflows",
                column: "EmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalWorkflowStep_WorkflowId_StepOrder",
                table: "ApprovalWorkflowStep",
                columns: new[] { "WorkflowId", "StepOrder" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ApprovalActionLogs");

            migrationBuilder.DropTable(
                name: "ApprovalInstanceApprover");

            migrationBuilder.DropTable(
                name: "ApprovalWorkflowApprover");

            migrationBuilder.DropTable(
                name: "ApprovalInstanceStep");

            migrationBuilder.DropTable(
                name: "ApprovalWorkflowStep");

            migrationBuilder.DropTable(
                name: "ApprovalInstances");

            migrationBuilder.DropTable(
                name: "ApprovalWorkflows");
        }
    }
}
