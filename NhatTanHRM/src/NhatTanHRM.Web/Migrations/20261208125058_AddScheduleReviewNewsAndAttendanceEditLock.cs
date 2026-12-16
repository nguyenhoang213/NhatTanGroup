using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace NhatTanHRM.Migrations
{
    /// <inheritdoc />
    public partial class AddScheduleReviewNewsAndAttendanceEditLock : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_ApprovalInstance_Request",
                table: "ApprovalInstances");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "EditLockedAt",
                table: "AttendanceClosingPeriods",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EditLockedBy",
                table: "AttendanceClosingPeriods",
                type: "nvarchar(450)",
                maxLength: 450,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "Level1EditingLocked",
                table: "AttendanceClosingPeriods",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<long>(
                name: "ScheduleReviewId",
                table: "ApprovalInstances",
                type: "bigint",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "NewsArticles",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Summary = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Body = table.Column<string>(type: "nvarchar(max)", maxLength: 50000, nullable: false),
                    AllEmployees = table.Column<bool>(type: "bit", nullable: false),
                    Status = table.Column<byte>(type: "tinyint", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    PublishedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NewsArticles", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ScheduleReviews",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BranchId = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<byte>(type: "tinyint", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    SubmittedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ConfirmedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    PublishedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    PublishedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScheduleReviews", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ScheduleReviews_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "BranchId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "NewsAttachments",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ArticleId = table.Column<int>(type: "int", nullable: false),
                    FileName = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    StorageName = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Length = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NewsAttachments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_NewsAttachments_NewsArticles_ArticleId",
                        column: x => x.ArticleId,
                        principalTable: "NewsArticles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "NewsRecipients",
                columns: table => new
                {
                    ArticleId = table.Column<int>(type: "int", nullable: false),
                    EmployeeId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NewsRecipients", x => new { x.ArticleId, x.EmployeeId });
                    table.ForeignKey(
                        name: "FK_NewsRecipients_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "Employees",
                        principalColumn: "EmployeeID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_NewsRecipients_NewsArticles_ArticleId",
                        column: x => x.ArticleId,
                        principalTable: "NewsArticles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ScheduleReviewItems",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ReviewId = table.Column<long>(type: "bigint", nullable: false),
                    EmployeeId = table.Column<int>(type: "int", nullable: false),
                    OriginalScheduleId = table.Column<long>(type: "bigint", nullable: true),
                    BeforeJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    AfterJson = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScheduleReviewItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ScheduleReviewItems_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "Employees",
                        principalColumn: "EmployeeID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ScheduleReviewItems_ScheduleReviews_ReviewId",
                        column: x => x.ReviewId,
                        principalTable: "ScheduleReviews",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "AuthV2Permissions",
                columns: new[] { "Id", "ActionCode", "ActionType", "Category", "Code", "CodeNormalized", "DefaultEligible", "Description", "IsActive", "ModuleCode", "SortOrder" },
                values: new object[,]
                {
                    { 238, "Submit", (byte)5, (byte)2, "Schedules.Submit", "SCHEDULES.SUBMIT", true, "Schedules.Submit (Quản lý)", true, "Schedules", 238 },
                    { 239, "Approve", (byte)5, (byte)2, "Schedules.Approve", "SCHEDULES.APPROVE", true, "Schedules.Approve (Quản lý)", true, "Schedules", 239 },
                    { 240, "Publish", (byte)5, (byte)2, "Schedules.Publish", "SCHEDULES.PUBLISH", true, "Schedules.Publish (Quản lý)", true, "Schedules", 240 },
                    { 241, "Edit", (byte)3, (byte)2, "InternalNews.Edit", "INTERNALNEWS.EDIT", true, "InternalNews.Edit (Quản lý)", true, "InternalNews", 241 },
                    { 242, "Publish", (byte)5, (byte)2, "InternalNews.Publish", "INTERNALNEWS.PUBLISH", true, "InternalNews.Publish (Quản lý)", true, "InternalNews", 242 }
                });

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalInstances_ScheduleReviewId",
                table: "ApprovalInstances",
                column: "ScheduleReviewId",
                unique: true,
                filter: "[ScheduleReviewId] IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ApprovalInstance_Request",
                table: "ApprovalInstances",
                sql: "(CASE WHEN [WorkRequestId] IS NULL THEN 0 ELSE 1 END + CASE WHEN [EmployeeChangeRequestId] IS NULL THEN 0 ELSE 1 END + CASE WHEN [AttendanceClosingVersionId] IS NULL THEN 0 ELSE 1 END + CASE WHEN [PayrollBatchVersionId] IS NULL THEN 0 ELSE 1 END + CASE WHEN [ScheduleReviewId] IS NULL THEN 0 ELSE 1 END) = 1");

            migrationBuilder.CreateIndex(
                name: "IX_NewsArticles_Status_PublishedAt",
                table: "NewsArticles",
                columns: new[] { "Status", "PublishedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_NewsAttachments_ArticleId",
                table: "NewsAttachments",
                column: "ArticleId");

            migrationBuilder.CreateIndex(
                name: "IX_NewsRecipients_EmployeeId",
                table: "NewsRecipients",
                column: "EmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleReviewItems_EmployeeId",
                table: "ScheduleReviewItems",
                column: "EmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleReviewItems_ReviewId_OriginalScheduleId",
                table: "ScheduleReviewItems",
                columns: new[] { "ReviewId", "OriginalScheduleId" },
                unique: true,
                filter: "[OriginalScheduleId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleReviews_BranchId",
                table: "ScheduleReviews",
                column: "BranchId",
                unique: true,
                filter: "[Status] IN (1, 2, 3)");

            migrationBuilder.AddForeignKey(
                name: "FK_ApprovalInstances_ScheduleReviews_ScheduleReviewId",
                table: "ApprovalInstances",
                column: "ScheduleReviewId",
                principalTable: "ScheduleReviews",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ApprovalInstances_ScheduleReviews_ScheduleReviewId",
                table: "ApprovalInstances");

            migrationBuilder.DropTable(
                name: "NewsAttachments");

            migrationBuilder.DropTable(
                name: "NewsRecipients");

            migrationBuilder.DropTable(
                name: "ScheduleReviewItems");

            migrationBuilder.DropTable(
                name: "NewsArticles");

            migrationBuilder.DropTable(
                name: "ScheduleReviews");

            migrationBuilder.DropIndex(
                name: "IX_ApprovalInstances_ScheduleReviewId",
                table: "ApprovalInstances");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ApprovalInstance_Request",
                table: "ApprovalInstances");

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 238);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 239);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 240);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 241);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 242);

            migrationBuilder.DropColumn(
                name: "EditLockedAt",
                table: "AttendanceClosingPeriods");

            migrationBuilder.DropColumn(
                name: "EditLockedBy",
                table: "AttendanceClosingPeriods");

            migrationBuilder.DropColumn(
                name: "Level1EditingLocked",
                table: "AttendanceClosingPeriods");

            migrationBuilder.DropColumn(
                name: "ScheduleReviewId",
                table: "ApprovalInstances");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ApprovalInstance_Request",
                table: "ApprovalInstances",
                sql: "(CASE WHEN [WorkRequestId] IS NULL THEN 0 ELSE 1 END + CASE WHEN [EmployeeChangeRequestId] IS NULL THEN 0 ELSE 1 END + CASE WHEN [AttendanceClosingVersionId] IS NULL THEN 0 ELSE 1 END + CASE WHEN [PayrollBatchVersionId] IS NULL THEN 0 ELSE 1 END) = 1");
        }
    }
}
