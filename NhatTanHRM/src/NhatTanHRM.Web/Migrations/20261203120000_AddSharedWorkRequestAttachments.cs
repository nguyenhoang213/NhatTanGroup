using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NhatTanHRM.Migrations
{
    /// <inheritdoc />
    public partial class AddSharedWorkRequestAttachments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "WorkRequestAttachments",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    WorkRequestId = table.Column<int>(type: "int", nullable: false),
                    FileName = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    StoragePath = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    FileSize = table.Column<long>(type: "bigint", nullable: false),
                    UploadedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkRequestAttachments", x => x.Id);
                    table.CheckConstraint("CK_WorkRequestAttachments_FileSize", "[FileSize] > 0 AND [FileSize] <= 5242880");
                    table.ForeignKey(
                        name: "FK_WorkRequestAttachments_WorkRequests_WorkRequestId",
                        column: x => x.WorkRequestId,
                        principalTable: "WorkRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_WorkRequestAttachments_StoragePath",
                table: "WorkRequestAttachments",
                column: "StoragePath",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkRequestAttachments_WorkRequestId",
                table: "WorkRequestAttachments",
                column: "WorkRequestId");

            // Giữ bảng và file cũ để có thể đối chiếu hoặc phục hồi thủ công.
            migrationBuilder.Sql("""
IF EXISTS (SELECT 1 FROM AttendanceExplanationAttachments WHERE LEN(StoragePath) > 493)
    THROW 51040, 'Legacy attachment path is too long to preserve.', 1;

INSERT INTO WorkRequestAttachments
    (WorkRequestId, FileName, StoragePath, ContentType, FileSize, UploadedByUserId, CreatedAt)
SELECT explanation.WorkRequestId, attachment.FileName,
       CONCAT(N'legacy/', REPLACE(attachment.StoragePath, N'\', N'/')),
       attachment.ContentType, attachment.FileSize,
       attachment.UploadedByUserId, attachment.CreatedAt
FROM AttendanceExplanationAttachments AS attachment
JOIN AttendanceExplanations AS explanation ON explanation.Id = attachment.AttendanceExplanationId;

INSERT INTO Permissions
    (Code, ModuleName, Name, Description, DisplayOrder, IsActive, ModuleCode, ActionCode, ActionType, SortOrder)
SELECT item.Code, N'Giải trình chấm công', item.Name,
       N'Quyền xử lý đơn giải trình chấm công.', item.SortOrder, 1,
       N'AttendanceExplanation', item.ActionCode, item.ActionType, item.SortOrder
FROM (VALUES
    (N'AttendanceExplanation.View', N'Xem đơn', N'View', N'View', 10),
    (N'AttendanceExplanation.Create', N'Gửi đơn', N'Create', N'Create', 20),
    (N'AttendanceExplanation.Approve', N'Duyệt đơn', N'Approve', N'Custom', 30),
    (N'AttendanceExplanation.Reject', N'Từ chối đơn', N'Reject', N'Custom', 40),
    (N'AttendanceExplanation.Cancel', N'Hủy đơn', N'Cancel', N'Custom', 50),
    (N'AttendanceExplanation.Download', N'Xem minh chứng', N'Download', N'Custom', 60),
    (N'AttendanceExplanation.Export', N'Xuất Excel', N'Export', N'Custom', 70)
) AS item(Code, Name, ActionCode, ActionType, SortOrder)
WHERE NOT EXISTS (SELECT 1 FROM Permissions AS existing WHERE existing.Code = item.Code);
""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
IF EXISTS (SELECT 1 FROM WorkRequestAttachments)
    THROW 51041, 'Cannot roll back attachments while files are recorded.', 1;
""");
            migrationBuilder.DropTable(name: "WorkRequestAttachments");
            migrationBuilder.Sql("""
DELETE FROM Permissions WHERE ModuleCode = N'AttendanceExplanation'
  AND Code IN (N'AttendanceExplanation.View', N'AttendanceExplanation.Create',
               N'AttendanceExplanation.Approve', N'AttendanceExplanation.Reject',
               N'AttendanceExplanation.Cancel', N'AttendanceExplanation.Download',
               N'AttendanceExplanation.Export')
  AND NOT EXISTS (SELECT 1 FROM RolePermissions WHERE PermissionId = Permissions.Id)
  AND NOT EXISTS (SELECT 1 FROM UserPermissions WHERE PermissionId = Permissions.Id);
""");
        }
    }
}
