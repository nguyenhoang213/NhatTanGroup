using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using NhatTanHRM.Data;

namespace NhatTanHRM.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261130180000_CompleteDynamicPermissions")]
public sealed class CompleteDynamicPermissions : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
IF OBJECT_ID(N'dbo.Permissions', N'U') IS NULL OR OBJECT_ID(N'dbo.RolePermissions', N'U') IS NULL OR OBJECT_ID(N'dbo.UserPermissions', N'U') IS NULL
    THROW 51010, 'Base permission migration must be applied first.', 1;

IF (SELECT COUNT_BIG(*) FROM AspNetUserRoles ur JOIN AspNetRoles r ON r.Id=ur.RoleId WHERE r.NormalizedName=N'SUPERADMIN') > 1
    THROW 51011, 'Multiple SuperAdmin accounts exist. Confirm the retained account before applying this migration.', 1;

IF COL_LENGTH(N'dbo.Permissions', N'Description') IS NULL
    ALTER TABLE dbo.Permissions ADD Description nvarchar(500) NOT NULL CONSTRAINT DF_Permissions_Description DEFAULT N'';
IF COL_LENGTH(N'dbo.Permissions', N'DisplayOrder') IS NULL
    ALTER TABLE dbo.Permissions ADD DisplayOrder int NOT NULL CONSTRAINT DF_Permissions_DisplayOrder DEFAULT 0;

IF OBJECT_ID(N'dbo.PermissionAuditLogs', N'U') IS NULL
BEGIN
    CREATE TABLE PermissionAuditLogs (
        Id bigint IDENTITY NOT NULL CONSTRAINT PK_PermissionAuditLogs PRIMARY KEY,
        ActorUserId nvarchar(450) NOT NULL,
        SubjectUserId nvarchar(450) NULL,
        RoleId nvarchar(450) NULL,
        Action nvarchar(60) NOT NULL,
        EntityType nvarchar(80) NOT NULL,
        EntityKey nvarchar(200) NOT NULL,
        BeforeJson nvarchar(max) NULL,
        AfterJson nvarchar(max) NULL,
        Reason nvarchar(max) NULL,
        IpAddress nvarchar(64) NULL,
        CreatedAtUtc datetime2 NOT NULL
    );
END;

IF OBJECT_ID(N'dbo.RoleMetadata', N'U') IS NULL
BEGIN
    CREATE TABLE RoleMetadata (
        RoleId nvarchar(450) NOT NULL CONSTRAINT PK_RoleMetadata PRIMARY KEY,
        Code nvarchar(80) NOT NULL,
        Description nvarchar(500) NOT NULL,
        IsActive bit NOT NULL CONSTRAINT DF_RoleMetadata_IsActive DEFAULT(1),
        CreatedAtUtc datetime2 NOT NULL,
        CreatedByUserId nvarchar(450) NULL,
        UpdatedAtUtc datetime2 NULL,
        UpdatedByUserId nvarchar(450) NULL,
        CONSTRAINT FK_RoleMetadata_AspNetRoles FOREIGN KEY (RoleId) REFERENCES AspNetRoles(Id) ON DELETE CASCADE
    );
    CREATE UNIQUE INDEX IX_RoleMetadata_Code ON RoleMetadata(Code);
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.RolePermissions') AND name=N'IX_RolePermissions_BranchId') CREATE INDEX IX_RolePermissions_BranchId ON RolePermissions(BranchId);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.RolePermissions') AND name=N'IX_RolePermissions_DepartmentId') CREATE INDEX IX_RolePermissions_DepartmentId ON RolePermissions(DepartmentId);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.RolePermissions') AND name=N'IX_RolePermissions_PermissionId') CREATE INDEX IX_RolePermissions_PermissionId ON RolePermissions(PermissionId);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.UserPermissions') AND name=N'IX_UserPermissions_BranchId') CREATE INDEX IX_UserPermissions_BranchId ON UserPermissions(BranchId);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.UserPermissions') AND name=N'IX_UserPermissions_DepartmentId') CREATE INDEX IX_UserPermissions_DepartmentId ON UserPermissions(DepartmentId);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.UserPermissions') AND name=N'IX_UserPermissions_PermissionId') CREATE INDEX IX_UserPermissions_PermissionId ON UserPermissions(PermissionId);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.PermissionAuditLogs') AND name=N'IX_PermissionAuditLogs_CreatedAtUtc_Id') CREATE INDEX IX_PermissionAuditLogs_CreatedAtUtc_Id ON PermissionAuditLogs(CreatedAtUtc,Id);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.PermissionAuditLogs') AND name=N'IX_PermissionAuditLogs_SubjectUserId') CREATE INDEX IX_PermissionAuditLogs_SubjectUserId ON PermissionAuditLogs(SubjectUserId);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.PermissionAuditLogs') AND name=N'IX_PermissionAuditLogs_RoleId') CREATE INDEX IX_PermissionAuditLogs_RoleId ON PermissionAuditLogs(RoleId);

EXEC(N'CREATE OR ALTER TRIGGER TR_AspNetUserRoles_ProtectSingleSuperAdmin ON AspNetUserRoles AFTER INSERT, UPDATE, DELETE AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @LockResult int;
    EXEC @LockResult = sys.sp_getapplock @Resource=N''SuperAdminMembership'', @LockMode=N''Exclusive'', @LockOwner=N''Transaction'', @LockTimeout=10000;
    IF @LockResult < 0 THROW 51014, ''Could not serialize SuperAdmin membership change.'', 1;
    IF EXISTS (SELECT 1 FROM deleted d JOIN AspNetRoles r ON r.Id=d.RoleId WHERE r.NormalizedName=N''SUPERADMIN'')
        THROW 51012, ''SuperAdmin membership cannot be changed through ordinary role administration.'', 1;
    IF (SELECT COUNT_BIG(*) FROM AspNetUserRoles ur JOIN AspNetRoles r ON r.Id=ur.RoleId WHERE r.NormalizedName=N''SUPERADMIN'') > 1
        THROW 51013, ''Only one SuperAdmin account is allowed.'', 1;
END');

INSERT INTO RolePermissions(RoleId, PermissionId, ScopeKind)
SELECT r.Id,p.Id,1 FROM AspNetRoles r CROSS JOIN Permissions p
WHERE r.NormalizedName=N'ADMIN'
AND LEFT(p.Code,CHARINDEX(N'.',p.Code)-1) IN (N'Employees',N'Education',N'Candidates',N'Contracts',N'PersonalContracts',N'ContractTypes',N'Profile',N'ProfileChanges',N'Shifts',N'SchedulePatterns',N'Schedules',N'PersonalSchedule',N'Leave',N'Overtime',N'LeaveTypes',N'LeaveBalances',N'OvertimeTypes',N'Notifications',N'Accounts',N'Dashboard')
AND NOT EXISTS(SELECT 1 FROM RolePermissions rp WHERE rp.RoleId=r.Id AND rp.PermissionId=p.Id AND rp.ScopeKind=1 AND rp.BranchId IS NULL AND rp.DepartmentId IS NULL);

INSERT INTO RolePermissions(RoleId, PermissionId, ScopeKind)
SELECT r.Id,p.Id,4 FROM AspNetRoles r CROSS JOIN Permissions p
WHERE r.NormalizedName=N'EMPLOYEE'
AND p.Code IN (N'Profile.View',N'Profile.Create',N'PersonalContracts.View',N'PersonalContracts.Download',N'PersonalSchedule.View',N'Leave.View',N'Leave.Create',N'Leave.Cancel',N'Leave.Download',N'Overtime.View',N'Overtime.Create',N'Overtime.Cancel',N'Overtime.Download',N'Notifications.View',N'Notifications.Edit',N'Notifications.Subscribe')
AND NOT EXISTS(SELECT 1 FROM RolePermissions rp WHERE rp.RoleId=r.Id AND rp.PermissionId=p.Id AND rp.ScopeKind=4 AND rp.BranchId IS NULL AND rp.DepartmentId IS NULL);

INSERT INTO RolePermissions(RoleId, PermissionId, ScopeKind)
SELECT r.Id,p.Id,4 FROM AspNetRoles r CROSS JOIN Permissions p
WHERE r.NormalizedName=N'EMPLOYEE' AND p.Code=N'Dashboard.View'
AND NOT EXISTS(SELECT 1 FROM RolePermissions rp WHERE rp.RoleId=r.Id AND rp.PermissionId=p.Id AND rp.ScopeKind=4 AND rp.BranchId IS NULL AND rp.DepartmentId IS NULL);

UPDATE p SET ModuleName=CASE LEFT(p.Code,CHARINDEX(N'.',p.Code)-1)
    WHEN N'Employees' THEN N'Nhân viên' WHEN N'Education' THEN N'Học vấn' WHEN N'Candidates' THEN N'Ứng viên'
    WHEN N'Branches' THEN N'Chi nhánh' WHEN N'Departments' THEN N'Phòng ban' WHEN N'Positions' THEN N'Chức vụ'
    WHEN N'Contracts' THEN N'Hợp đồng' WHEN N'PersonalContracts' THEN N'Hợp đồng cá nhân' WHEN N'ContractTypes' THEN N'Loại hợp đồng'
    WHEN N'Profile' THEN N'Hồ sơ cá nhân' WHEN N'ProfileChanges' THEN N'Yêu cầu hồ sơ' WHEN N'Shifts' THEN N'Ca làm việc'
    WHEN N'SchedulePatterns' THEN N'Mẫu lịch' WHEN N'Schedules' THEN N'Lịch làm việc' WHEN N'PersonalSchedule' THEN N'Lịch cá nhân'
    WHEN N'Leave' THEN N'Nghỉ phép' WHEN N'Overtime' THEN N'Tăng ca' WHEN N'LeaveTypes' THEN N'Loại nghỉ'
    WHEN N'LeaveBalances' THEN N'Số dư phép' WHEN N'OvertimeTypes' THEN N'Loại tăng ca' WHEN N'OvertimeRates' THEN N'Hệ số tăng ca'
    WHEN N'Holidays' THEN N'Ngày lễ' WHEN N'AttendanceDevices' THEN N'Thiết bị chấm công'
    WHEN N'AttendanceMappings' THEN N'Ánh xạ chấm công' WHEN N'AttendanceEvents' THEN N'Dữ liệu chấm công'
    WHEN N'Notifications' THEN N'Thông báo' WHEN N'Accounts' THEN N'Tài khoản' WHEN N'Dashboard' THEN N'Tổng quan'
    WHEN N'Administration' THEN N'Quản trị hệ thống' ELSE LEFT(p.Code,CHARINDEX(N'.',p.Code)-1) END,
    Name=CASE SUBSTRING(p.Code,CHARINDEX(N'.',p.Code)+1,100)
    WHEN N'View' THEN N'Xem' WHEN N'Create' THEN N'Tạo' WHEN N'Edit' THEN N'Sửa' WHEN N'Delete' THEN N'Xóa'
    WHEN N'Export' THEN N'Xuất dữ liệu' WHEN N'Import' THEN N'Nhập dữ liệu' WHEN N'Download' THEN N'Tải tệp'
    WHEN N'Approve' THEN N'Phê duyệt' WHEN N'Reject' THEN N'Từ chối' WHEN N'Cancel' THEN N'Hủy'
    WHEN N'Renew' THEN N'Gia hạn' WHEN N'Terminate' THEN N'Chấm dứt' WHEN N'Plan' THEN N'Lập lịch'
    WHEN N'Save' THEN N'Lưu' WHEN N'History' THEN N'Xem lịch sử' WHEN N'Status' THEN N'Đổi trạng thái'
    WHEN N'Confirm' THEN N'Xác nhận' WHEN N'Report' THEN N'Xem báo cáo' WHEN N'Resolve' THEN N'Xử lý'
    WHEN N'Reprocess' THEN N'Xử lý lại' WHEN N'Subscribe' THEN N'Đăng ký thiết bị' WHEN N'Manage' THEN N'Quản lý'
    ELSE SUBSTRING(p.Code,CHARINDEX(N'.',p.Code)+1,100) END
FROM Permissions p;
UPDATE Permissions SET Description=CONCAT(N'Cho phép ', Name, N' trong phân hệ ', ModuleName, N'.')
WHERE Description=N'';
""");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Migration bổ sung quyền không có rollback phá hủy; phục hồi bằng backup sau khi đánh giá dữ liệu.");
}
