using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace NhatTanHRM.Migrations
{
    /// <inheritdoc />
    public partial class AddAttendanceClosing : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_ApprovalInstance_Request",
                table: "ApprovalInstances");

            migrationBuilder.AddColumn<long>(
                name: "AttendanceClosingVersionId",
                table: "ApprovalInstances",
                type: "bigint",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AttendanceClosingPeriods",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BranchId = table.Column<int>(type: "int", nullable: false),
                    Month = table.Column<DateOnly>(type: "date", nullable: false),
                    Status = table.Column<byte>(type: "tinyint", nullable: false),
                    Revision = table.Column<int>(type: "int", nullable: false),
                    LatestVersion = table.Column<int>(type: "int", nullable: false),
                    OfficialVersion = table.Column<int>(type: "int", nullable: true),
                    SourceChanged = table.Column<bool>(type: "bit", nullable: false),
                    CalculatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ClosedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ClosedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AttendanceClosingPeriods", x => x.Id);
                    table.CheckConstraint("CK_AttendanceClosingPeriod_Month", "DAY([Month]) = 1");
                    table.CheckConstraint("CK_AttendanceClosingPeriod_State", "[Status] BETWEEN 0 AND 6 AND [LatestVersion]>=0 AND ([OfficialVersion] IS NULL OR [OfficialVersion]<=[LatestVersion]) AND ([Status]<>5 OR [OfficialVersion]=[LatestVersion])");
                    table.ForeignKey(
                        name: "FK_AttendanceClosingPeriods_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "BranchId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AttendanceClosingSourceCursors",
                columns: table => new
                {
                    Id = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    ReceivedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    EventId = table.Column<long>(type: "bigint", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AttendanceClosingSourceCursors", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AttendanceClosingConfirmations",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PeriodId = table.Column<long>(type: "bigint", nullable: false),
                    EmployeeId = table.Column<int>(type: "int", nullable: false),
                    Day = table.Column<DateOnly>(type: "date", nullable: false),
                    Kind = table.Column<byte>(type: "tinyint", nullable: false),
                    Eligible = table.Column<bool>(type: "bit", nullable: false),
                    Credit = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    BasisJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ActorUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    ConfirmedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AttendanceClosingConfirmations", x => x.Id);
                    table.CheckConstraint("CK_AttendanceClosingConfirmation_Credit", "[Credit] IS NULL OR TRY_CONVERT(float, [Credit]) >= 0");
                    table.ForeignKey(
                        name: "FK_AttendanceClosingConfirmations_AttendanceClosingPeriods_PeriodId",
                        column: x => x.PeriodId,
                        principalTable: "AttendanceClosingPeriods",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AttendanceClosingConfirmations_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "Employees",
                        principalColumn: "EmployeeID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AttendanceClosingRefreshes",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PeriodId = table.Column<long>(type: "bigint", nullable: false),
                    EmployeeId = table.Column<int>(type: "int", nullable: true),
                    RequestedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CompletedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    LeaseUntil = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Attempts = table.Column<int>(type: "int", nullable: false),
                    Error = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AttendanceClosingRefreshes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AttendanceClosingRefreshes_AttendanceClosingPeriods_PeriodId",
                        column: x => x.PeriodId,
                        principalTable: "AttendanceClosingPeriods",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AttendanceClosingRefreshes_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "Employees",
                        principalColumn: "EmployeeID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AttendanceClosingVersions",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PeriodId = table.Column<long>(type: "bigint", nullable: false),
                    Number = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<byte>(type: "tinyint", nullable: false),
                    SubmittedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    SubmittedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    ClosedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ClosedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ChecksJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AttendanceClosingVersions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AttendanceClosingVersions_AttendanceClosingPeriods_PeriodId",
                        column: x => x.PeriodId,
                        principalTable: "AttendanceClosingPeriods",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AttendanceClosingResults",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PeriodId = table.Column<long>(type: "bigint", nullable: false),
                    VersionId = table.Column<long>(type: "bigint", nullable: true),
                    EmployeeId = table.Column<int>(type: "int", nullable: false),
                    EmployeeCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    EmployeeName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    ReportJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    SourceJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    SummaryJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    IssuesJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CalculatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AttendanceClosingResults", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AttendanceClosingResults_AttendanceClosingPeriods_PeriodId",
                        column: x => x.PeriodId,
                        principalTable: "AttendanceClosingPeriods",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AttendanceClosingResults_AttendanceClosingVersions_VersionId",
                        column: x => x.VersionId,
                        principalTable: "AttendanceClosingVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AttendanceClosingResults_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "Employees",
                        principalColumn: "EmployeeID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "AuthV2Permissions",
                columns: new[] { "Id", "ActionCode", "ActionType", "Category", "Code", "CodeNormalized", "DefaultEligible", "Description", "IsActive", "ModuleCode", "SortOrder" },
                values: new object[,]
                {
                    { 183, "View", (byte)1, (byte)2, "AttendanceClosing.View", "ATTENDANCECLOSING.VIEW", true, "AttendanceClosing.View (Quản lý)", true, "AttendanceClosing", 183 },
                    { 184, "Submit", (byte)5, (byte)2, "AttendanceClosing.Submit", "ATTENDANCECLOSING.SUBMIT", true, "AttendanceClosing.Submit (Quản lý)", true, "AttendanceClosing", 184 },
                    { 185, "Approve", (byte)5, (byte)2, "AttendanceClosing.Approve", "ATTENDANCECLOSING.APPROVE", true, "AttendanceClosing.Approve (Quản lý)", true, "AttendanceClosing", 185 },
                    { 186, "Reopen", (byte)5, (byte)2, "AttendanceClosing.Reopen", "ATTENDANCECLOSING.REOPEN", true, "AttendanceClosing.Reopen (Quản lý)", true, "AttendanceClosing", 186 },
                    { 187, "History", (byte)5, (byte)2, "AttendanceClosing.History", "ATTENDANCECLOSING.HISTORY", true, "AttendanceClosing.History (Quản lý)", true, "AttendanceClosing", 187 },
                    { 188, "Recalculate", (byte)5, (byte)2, "AttendanceClosing.Recalculate", "ATTENDANCECLOSING.RECALCULATE", true, "AttendanceClosing.Recalculate (Quản lý)", true, "AttendanceClosing", 188 },
                    { 189, "Confirm", (byte)5, (byte)2, "AttendanceClosing.Confirm", "ATTENDANCECLOSING.CONFIRM", true, "AttendanceClosing.Confirm (Quản lý)", true, "AttendanceClosing", 189 },
                    { 190, "Adjust", (byte)5, (byte)2, "AttendanceClosing.Adjust", "ATTENDANCECLOSING.ADJUST", true, "AttendanceClosing.Adjust (Quản lý)", true, "AttendanceClosing", 190 },
                    { 191, "Export", (byte)5, (byte)2, "AttendanceClosing.Export", "ATTENDANCECLOSING.EXPORT", true, "AttendanceClosing.Export (Quản lý)", true, "AttendanceClosing", 191 }
                });

            migrationBuilder.InsertData(
                table: "AuthV2PermissionDependencies",
                columns: new[] { "PermissionId", "RequiredPermissionId" },
                values: new object[,]
                {
                    { 187, 183 },
                    { 191, 183 }
                });

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalInstances_AttendanceClosingVersionId",
                table: "ApprovalInstances",
                column: "AttendanceClosingVersionId",
                unique: true,
                filter: "[AttendanceClosingVersionId] IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ApprovalInstance_Request",
                table: "ApprovalInstances",
                sql: "(CASE WHEN [WorkRequestId] IS NULL THEN 0 ELSE 1 END + CASE WHEN [EmployeeChangeRequestId] IS NULL THEN 0 ELSE 1 END + CASE WHEN [AttendanceClosingVersionId] IS NULL THEN 0 ELSE 1 END) = 1");

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceClosingConfirmations_EmployeeId_Day",
                table: "AttendanceClosingConfirmations",
                columns: new[] { "EmployeeId", "Day" },
                unique: true,
                filter: "[Kind] = 1 AND [Eligible] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceClosingConfirmations_PeriodId_EmployeeId_Day_Kind",
                table: "AttendanceClosingConfirmations",
                columns: new[] { "PeriodId", "EmployeeId", "Day", "Kind" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceClosingPeriods_BranchId_Month",
                table: "AttendanceClosingPeriods",
                columns: new[] { "BranchId", "Month" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceClosingRefreshes_CompletedAt_RequestedAt",
                table: "AttendanceClosingRefreshes",
                columns: new[] { "CompletedAt", "RequestedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceClosingRefreshes_EmployeeId",
                table: "AttendanceClosingRefreshes",
                column: "EmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceClosingRefreshes_PeriodId_EmployeeId",
                table: "AttendanceClosingRefreshes",
                columns: new[] { "PeriodId", "EmployeeId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceClosingResults_EmployeeId",
                table: "AttendanceClosingResults",
                column: "EmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceClosingResults_PeriodId_EmployeeId",
                table: "AttendanceClosingResults",
                columns: new[] { "PeriodId", "EmployeeId" },
                unique: true,
                filter: "[VersionId] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceClosingResults_PeriodId_VersionId",
                table: "AttendanceClosingResults",
                columns: new[] { "PeriodId", "VersionId" });

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceClosingResults_VersionId_EmployeeId",
                table: "AttendanceClosingResults",
                columns: new[] { "VersionId", "EmployeeId" },
                unique: true,
                filter: "[VersionId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceClosingVersions_PeriodId_Number",
                table: "AttendanceClosingVersions",
                columns: new[] { "PeriodId", "Number" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_ApprovalInstances_AttendanceClosingVersions_AttendanceClosingVersionId",
                table: "ApprovalInstances",
                column: "AttendanceClosingVersionId",
                principalTable: "AttendanceClosingVersions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
            migrationBuilder.Sql("""
                CREATE OR ALTER TRIGGER dbo.TR_AttendanceClosingResults_Immutable
                ON dbo.AttendanceClosingResults AFTER INSERT, UPDATE, DELETE AS
                BEGIN
                    SET NOCOUNT ON;
                    IF EXISTS(SELECT 1 FROM deleted d LEFT JOIN inserted i ON i.Id=d.Id
                        WHERE d.VersionId IS NOT NULL OR i.VersionId IS NOT NULL)
                        THROW 51041, 'Attendance closing snapshots are immutable.', 1;
                    IF EXISTS(SELECT 1 FROM inserted i JOIN AttendanceClosingVersions v ON v.Id=i.VersionId WHERE v.PeriodId<>i.PeriodId)
                        THROW 51042, 'Snapshot version belongs to another period.', 1;
                END;
                """);
            migrationBuilder.Sql("""
                CREATE OR ALTER TRIGGER dbo.TR_AttendanceClosingVersions_History
                ON dbo.AttendanceClosingVersions AFTER UPDATE, DELETE AS
                BEGIN
                    SET NOCOUNT ON;
                    IF EXISTS(SELECT 1 FROM deleted d LEFT JOIN inserted i ON i.Id=d.Id
                        WHERE i.Id IS NULL OR d.Status=5 OR d.PeriodId<>i.PeriodId OR d.Number<>i.Number
                        OR d.SubmittedAt<>i.SubmittedAt OR d.SubmittedBy COLLATE Latin1_General_100_BIN2<>i.SubmittedBy COLLATE Latin1_General_100_BIN2
                        OR d.ChecksJson COLLATE Latin1_General_100_BIN2<>i.ChecksJson COLLATE Latin1_General_100_BIN2)
                        THROW 51043, 'Attendance closing history is immutable.', 1;
                END;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ApprovalInstances_AttendanceClosingVersions_AttendanceClosingVersionId",
                table: "ApprovalInstances");

            migrationBuilder.DropTable(
                name: "AttendanceClosingConfirmations");

            migrationBuilder.DropTable(
                name: "AttendanceClosingRefreshes");

            migrationBuilder.DropTable(
                name: "AttendanceClosingResults");

            migrationBuilder.DropTable(
                name: "AttendanceClosingSourceCursors");

            migrationBuilder.DropTable(
                name: "AttendanceClosingVersions");

            migrationBuilder.DropTable(
                name: "AttendanceClosingPeriods");

            migrationBuilder.DropIndex(
                name: "IX_ApprovalInstances_AttendanceClosingVersionId",
                table: "ApprovalInstances");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ApprovalInstance_Request",
                table: "ApprovalInstances");

            migrationBuilder.DeleteData(
                table: "AuthV2PermissionDependencies",
                keyColumns: new[] { "PermissionId", "RequiredPermissionId" },
                keyValues: new object[] { 187, 183 });

            migrationBuilder.DeleteData(
                table: "AuthV2PermissionDependencies",
                keyColumns: new[] { "PermissionId", "RequiredPermissionId" },
                keyValues: new object[] { 191, 183 });

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 184);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 185);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 186);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 188);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 189);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 190);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 183);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 187);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 191);

            migrationBuilder.DropColumn(
                name: "AttendanceClosingVersionId",
                table: "ApprovalInstances");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ApprovalInstance_Request",
                table: "ApprovalInstances",
                sql: "([WorkRequestId] IS NOT NULL AND [EmployeeChangeRequestId] IS NULL) OR ([WorkRequestId] IS NULL AND [EmployeeChangeRequestId] IS NOT NULL)");
        }
    }
}
