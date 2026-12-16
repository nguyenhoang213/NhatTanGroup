using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NhatTanHRM.Migrations
{
    /// <inheritdoc />
    public partial class AddWorkManagement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "WorkGroups",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Color = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    CreatedByEmployeeId = table.Column<int>(type: "int", nullable: false),
                    IsArchived = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkGroups", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WorkGroups_Employees_CreatedByEmployeeId",
                        column: x => x.CreatedByEmployeeId,
                        principalTable: "Employees",
                        principalColumn: "EmployeeID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkPersonalGroups",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EmployeeId = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Color = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    IsCollapsed = table.Column<bool>(type: "bit", nullable: false),
                    IsArchived = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkPersonalGroups", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WorkPersonalGroups_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "Employees",
                        principalColumn: "EmployeeID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkProjects",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedByEmployeeId = table.Column<int>(type: "int", nullable: false),
                    ManagerEmployeeId = table.Column<int>(type: "int", nullable: true),
                    StartDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ExpectedEndDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ActualEndDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Priority = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    Progress = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    Color = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    IsPrivate = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkProjects", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WorkProjects_Employees_CreatedByEmployeeId",
                        column: x => x.CreatedByEmployeeId,
                        principalTable: "Employees",
                        principalColumn: "EmployeeID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkProjects_Employees_ManagerEmployeeId",
                        column: x => x.ManagerEmployeeId,
                        principalTable: "Employees",
                        principalColumn: "EmployeeID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkUserPreferences",
                columns: table => new
                {
                    UserId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    ActiveTab = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ViewMode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    FilterJson = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkUserPreferences", x => x.UserId);
                    table.ForeignKey(
                        name: "FK_WorkUserPreferences_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "WorkProjectMembers",
                columns: table => new
                {
                    WorkProjectId = table.Column<int>(type: "int", nullable: false),
                    EmployeeId = table.Column<int>(type: "int", nullable: false),
                    AddedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkProjectMembers", x => new { x.WorkProjectId, x.EmployeeId });
                    table.ForeignKey(
                        name: "FK_WorkProjectMembers_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "Employees",
                        principalColumn: "EmployeeID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkProjectMembers_WorkProjects_WorkProjectId",
                        column: x => x.WorkProjectId,
                        principalTable: "WorkProjects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "WorkTasks",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ParentTaskId = table.Column<int>(type: "int", nullable: true),
                    WorkProjectId = table.Column<int>(type: "int", nullable: true),
                    WorkGroupId = table.Column<int>(type: "int", nullable: true),
                    CreatedByEmployeeId = table.Column<int>(type: "int", nullable: false),
                    AssignedToEmployeeId = table.Column<int>(type: "int", nullable: false),
                    BranchId = table.Column<int>(type: "int", nullable: true),
                    DepartmentId = table.Column<int>(type: "int", nullable: true),
                    StartAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DueAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CompletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Priority = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    Progress = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    ProgressMethod = table.Column<int>(type: "int", nullable: false),
                    Weight = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false),
                    RequiresReview = table.Column<bool>(type: "bit", nullable: false),
                    ReviewerEmployeeId = table.Column<int>(type: "int", nullable: true),
                    Result = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    BlockReason = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CancellationReason = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsArchived = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkTasks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WorkTasks_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "BranchId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkTasks_Departments_DepartmentId",
                        column: x => x.DepartmentId,
                        principalTable: "Departments",
                        principalColumn: "DepartmentId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkTasks_Employees_AssignedToEmployeeId",
                        column: x => x.AssignedToEmployeeId,
                        principalTable: "Employees",
                        principalColumn: "EmployeeID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkTasks_Employees_CreatedByEmployeeId",
                        column: x => x.CreatedByEmployeeId,
                        principalTable: "Employees",
                        principalColumn: "EmployeeID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkTasks_Employees_ReviewerEmployeeId",
                        column: x => x.ReviewerEmployeeId,
                        principalTable: "Employees",
                        principalColumn: "EmployeeID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkTasks_WorkGroups_WorkGroupId",
                        column: x => x.WorkGroupId,
                        principalTable: "WorkGroups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkTasks_WorkProjects_WorkProjectId",
                        column: x => x.WorkProjectId,
                        principalTable: "WorkProjects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkTasks_WorkTasks_ParentTaskId",
                        column: x => x.ParentTaskId,
                        principalTable: "WorkTasks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkPersonalGroupTasks",
                columns: table => new
                {
                    WorkPersonalGroupId = table.Column<int>(type: "int", nullable: false),
                    WorkTaskId = table.Column<int>(type: "int", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkPersonalGroupTasks", x => new { x.WorkPersonalGroupId, x.WorkTaskId });
                    table.ForeignKey(
                        name: "FK_WorkPersonalGroupTasks_WorkPersonalGroups_WorkPersonalGroupId",
                        column: x => x.WorkPersonalGroupId,
                        principalTable: "WorkPersonalGroups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_WorkPersonalGroupTasks_WorkTasks_WorkTaskId",
                        column: x => x.WorkTaskId,
                        principalTable: "WorkTasks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "WorkTaskChecklists",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    WorkTaskId = table.Column<int>(type: "int", nullable: false),
                    Content = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    IsCompleted = table.Column<bool>(type: "bit", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    CompletedByEmployeeId = table.Column<int>(type: "int", nullable: true),
                    CompletedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkTaskChecklists", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WorkTaskChecklists_Employees_CompletedByEmployeeId",
                        column: x => x.CompletedByEmployeeId,
                        principalTable: "Employees",
                        principalColumn: "EmployeeID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkTaskChecklists_WorkTasks_WorkTaskId",
                        column: x => x.WorkTaskId,
                        principalTable: "WorkTasks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "WorkTaskComments",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    WorkTaskId = table.Column<int>(type: "int", nullable: false),
                    EmployeeId = table.Column<int>(type: "int", nullable: false),
                    ParentCommentId = table.Column<long>(type: "bigint", nullable: true),
                    Content = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    IsEdited = table.Column<bool>(type: "bit", nullable: false),
                    IsHidden = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EditedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkTaskComments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WorkTaskComments_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "Employees",
                        principalColumn: "EmployeeID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkTaskComments_WorkTaskComments_ParentCommentId",
                        column: x => x.ParentCommentId,
                        principalTable: "WorkTaskComments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkTaskComments_WorkTasks_WorkTaskId",
                        column: x => x.WorkTaskId,
                        principalTable: "WorkTasks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "WorkTaskHistories",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    WorkTaskId = table.Column<int>(type: "int", nullable: false),
                    ActorEmployeeId = table.Column<int>(type: "int", nullable: false),
                    Action = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    BeforeJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    AfterJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Note = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkTaskHistories", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WorkTaskHistories_Employees_ActorEmployeeId",
                        column: x => x.ActorEmployeeId,
                        principalTable: "Employees",
                        principalColumn: "EmployeeID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkTaskHistories_WorkTasks_WorkTaskId",
                        column: x => x.WorkTaskId,
                        principalTable: "WorkTasks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "WorkTaskParticipants",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    WorkTaskId = table.Column<int>(type: "int", nullable: false),
                    EmployeeId = table.Column<int>(type: "int", nullable: false),
                    Role = table.Column<int>(type: "int", nullable: false),
                    AddedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkTaskParticipants", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WorkTaskParticipants_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "Employees",
                        principalColumn: "EmployeeID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkTaskParticipants_WorkTasks_WorkTaskId",
                        column: x => x.WorkTaskId,
                        principalTable: "WorkTasks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "WorkTaskProgressLogs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    WorkTaskId = table.Column<int>(type: "int", nullable: false),
                    EmployeeId = table.Column<int>(type: "int", nullable: false),
                    OldProgress = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    NewProgress = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    Report = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    BlockReason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkTaskProgressLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WorkTaskProgressLogs_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "Employees",
                        principalColumn: "EmployeeID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkTaskProgressLogs_WorkTasks_WorkTaskId",
                        column: x => x.WorkTaskId,
                        principalTable: "WorkTasks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_WorkGroups_CreatedByEmployeeId",
                table: "WorkGroups",
                column: "CreatedByEmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkPersonalGroups_EmployeeId_Name",
                table: "WorkPersonalGroups",
                columns: new[] { "EmployeeId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkPersonalGroupTasks_WorkTaskId",
                table: "WorkPersonalGroupTasks",
                column: "WorkTaskId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkProjectMembers_EmployeeId",
                table: "WorkProjectMembers",
                column: "EmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkProjects_Code",
                table: "WorkProjects",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkProjects_CreatedByEmployeeId",
                table: "WorkProjects",
                column: "CreatedByEmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkProjects_ManagerEmployeeId",
                table: "WorkProjects",
                column: "ManagerEmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkTaskChecklists_CompletedByEmployeeId",
                table: "WorkTaskChecklists",
                column: "CompletedByEmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkTaskChecklists_WorkTaskId",
                table: "WorkTaskChecklists",
                column: "WorkTaskId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkTaskComments_EmployeeId",
                table: "WorkTaskComments",
                column: "EmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkTaskComments_ParentCommentId",
                table: "WorkTaskComments",
                column: "ParentCommentId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkTaskComments_WorkTaskId",
                table: "WorkTaskComments",
                column: "WorkTaskId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkTaskHistories_ActorEmployeeId",
                table: "WorkTaskHistories",
                column: "ActorEmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkTaskHistories_WorkTaskId_CreatedAtUtc",
                table: "WorkTaskHistories",
                columns: new[] { "WorkTaskId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkTaskParticipants_EmployeeId",
                table: "WorkTaskParticipants",
                column: "EmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkTaskParticipants_WorkTaskId_EmployeeId_Role",
                table: "WorkTaskParticipants",
                columns: new[] { "WorkTaskId", "EmployeeId", "Role" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkTaskProgressLogs_EmployeeId",
                table: "WorkTaskProgressLogs",
                column: "EmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkTaskProgressLogs_WorkTaskId_CreatedAtUtc",
                table: "WorkTaskProgressLogs",
                columns: new[] { "WorkTaskId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkTasks_AssignedToEmployeeId_Status_DueAt",
                table: "WorkTasks",
                columns: new[] { "AssignedToEmployeeId", "Status", "DueAt" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkTasks_BranchId",
                table: "WorkTasks",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkTasks_Code",
                table: "WorkTasks",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkTasks_CreatedByEmployeeId",
                table: "WorkTasks",
                column: "CreatedByEmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkTasks_DepartmentId",
                table: "WorkTasks",
                column: "DepartmentId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkTasks_ParentTaskId_CreatedAtUtc",
                table: "WorkTasks",
                columns: new[] { "ParentTaskId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkTasks_ReviewerEmployeeId",
                table: "WorkTasks",
                column: "ReviewerEmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkTasks_WorkGroupId",
                table: "WorkTasks",
                column: "WorkGroupId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkTasks_WorkProjectId_Status",
                table: "WorkTasks",
                columns: new[] { "WorkProjectId", "Status" });

            migrationBuilder.Sql("""
INSERT INTO Permissions(Code, ModuleName, Name, Description, DisplayOrder, IsActive, ModuleCode, ActionCode, ActionType, SortOrder)
SELECT v.Code, v.ModuleName, v.Name, N'Quyền trong phân hệ quản lý công việc.', v.SortOrder, 1, v.ModuleCode, v.ActionCode, N'Custom', v.SortOrder
FROM (VALUES
 (N'WorkTasks.View',N'Công việc cá nhân',N'Xem công việc',N'WorkTasks',N'View',10),
 (N'WorkTasks.Create',N'Công việc cá nhân',N'Tạo công việc',N'WorkTasks',N'Create',20),
 (N'WorkTasks.Progress',N'Công việc cá nhân',N'Cập nhật tiến độ',N'WorkTasks',N'Progress',30),
 (N'WorkTasks.Comment',N'Công việc cá nhân',N'Bình luận',N'WorkTasks',N'Comment',40),
 (N'WorkTasks.Checklist',N'Công việc cá nhân',N'Quản lý checklist',N'WorkTasks',N'Checklist',50),
 (N'WorkTasks.Groups',N'Nhóm công việc cá nhân',N'Quản lý nhóm cá nhân',N'WorkTasks',N'Groups',60),
 (N'WorkTasks.Assign',N'Giao việc',N'Giao việc',N'WorkTasks',N'Assign',70),
 (N'WorkTasks.Manage',N'Quản lý công việc',N'Quản lý công việc trong phạm vi',N'WorkTasks',N'Manage',80),
 (N'WorkReports.View',N'Báo cáo công việc',N'Xem báo cáo',N'WorkReports',N'View',90),
 (N'WorkReports.Export',N'Báo cáo công việc',N'Xuất Excel',N'WorkReports',N'Export',100)
) v(Code,ModuleName,Name,ModuleCode,ActionCode,SortOrder)
WHERE NOT EXISTS (SELECT 1 FROM Permissions p WHERE p.Code=v.Code);
INSERT INTO RolePermissions(RoleId, PermissionId, ScopeKind)
SELECT r.Id,p.Id,1 FROM AspNetRoles r CROSS JOIN Permissions p
WHERE r.NormalizedName=N'ADMIN' AND p.Code IN (N'WorkTasks.Assign',N'WorkTasks.Manage',N'WorkReports.View',N'WorkReports.Export')
AND NOT EXISTS (SELECT 1 FROM RolePermissions x WHERE x.RoleId=r.Id AND x.PermissionId=p.Id AND x.ScopeKind=1 AND x.BranchId IS NULL AND x.DepartmentId IS NULL);
INSERT INTO RolePermissions(RoleId, PermissionId, ScopeKind)
SELECT r.Id,p.Id,4 FROM AspNetRoles r CROSS JOIN Permissions p
WHERE r.NormalizedName=N'EMPLOYEE' AND p.Code IN (N'WorkTasks.View',N'WorkTasks.Create',N'WorkTasks.Progress',N'WorkTasks.Comment',N'WorkTasks.Checklist',N'WorkTasks.Groups')
AND NOT EXISTS (SELECT 1 FROM RolePermissions x WHERE x.RoleId=r.Id AND x.PermissionId=p.Id AND x.ScopeKind=4 AND x.BranchId IS NULL AND x.DepartmentId IS NULL);
""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "WorkPersonalGroupTasks");

            migrationBuilder.DropTable(
                name: "WorkProjectMembers");

            migrationBuilder.DropTable(
                name: "WorkTaskChecklists");

            migrationBuilder.DropTable(
                name: "WorkTaskComments");

            migrationBuilder.DropTable(
                name: "WorkTaskHistories");

            migrationBuilder.DropTable(
                name: "WorkTaskParticipants");

            migrationBuilder.DropTable(
                name: "WorkTaskProgressLogs");

            migrationBuilder.DropTable(
                name: "WorkUserPreferences");

            migrationBuilder.DropTable(
                name: "WorkPersonalGroups");

            migrationBuilder.DropTable(
                name: "WorkTasks");

            migrationBuilder.DropTable(
                name: "WorkGroups");

            migrationBuilder.DropTable(
                name: "WorkProjects");
        }
    }
}
