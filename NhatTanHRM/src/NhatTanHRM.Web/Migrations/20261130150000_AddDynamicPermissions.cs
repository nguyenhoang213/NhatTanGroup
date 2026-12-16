using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using NhatTanHRM.Data;

namespace NhatTanHRM.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261130150000_AddDynamicPermissions")]
public sealed class AddDynamicPermissions : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
IF (SELECT COUNT_BIG(*) FROM AspNetUserRoles ur JOIN AspNetRoles r ON r.Id=ur.RoleId WHERE r.NormalizedName=N'SUPERADMIN') > 1
    THROW 51000, 'Multiple SuperAdmin accounts exist. Confirm the retained account before applying this migration.', 1;

CREATE TABLE Permissions (
    Id int IDENTITY PRIMARY KEY,
    Code nvarchar(100) NOT NULL UNIQUE,
    ModuleName nvarchar(120) NOT NULL,
    Name nvarchar(120) NOT NULL,
    Description nvarchar(500) NOT NULL DEFAULT N'',
    DisplayOrder int NOT NULL DEFAULT 0,
    IsActive bit NOT NULL DEFAULT 1
);
CREATE TABLE RolePermissions (
    Id int IDENTITY PRIMARY KEY,
    RoleId nvarchar(450) NOT NULL REFERENCES AspNetRoles(Id) ON DELETE CASCADE,
    PermissionId int NOT NULL REFERENCES Permissions(Id),
    
    ScopeKind tinyint NOT NULL,
    BranchId int NULL REFERENCES Branches(BranchId),
    DepartmentId int NULL REFERENCES Departments(DepartmentId),
    CHECK ((ScopeKind IN (1,4) AND BranchId IS NULL AND DepartmentId IS NULL)
        OR (ScopeKind=2 AND BranchId IS NOT NULL AND DepartmentId IS NULL)
        OR (ScopeKind=3 AND DepartmentId IS NOT NULL AND BranchId IS NULL)),
    UNIQUE (RoleId, PermissionId, ScopeKind, BranchId, DepartmentId)
);
CREATE TABLE UserPermissions (
    Id int IDENTITY PRIMARY KEY,
    UserId nvarchar(450) NOT NULL REFERENCES AspNetUsers(Id) ON DELETE CASCADE,
    PermissionId int NOT NULL REFERENCES Permissions(Id),
    Denied bit NOT NULL DEFAULT 0,
    ScopeKind tinyint NOT NULL,
    BranchId int NULL REFERENCES Branches(BranchId),
    DepartmentId int NULL REFERENCES Departments(DepartmentId),
    CHECK ((ScopeKind IN (1,4) AND BranchId IS NULL AND DepartmentId IS NULL)
        OR (ScopeKind=2 AND BranchId IS NOT NULL AND DepartmentId IS NULL)
        OR (ScopeKind=3 AND DepartmentId IS NOT NULL AND BranchId IS NULL)),
    UNIQUE (UserId, PermissionId, ScopeKind, BranchId, DepartmentId)
);
CREATE TABLE PermissionAuditLogs (
    Id bigint IDENTITY PRIMARY KEY,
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
CREATE TABLE RoleMetadata (
    RoleId nvarchar(450) NOT NULL PRIMARY KEY REFERENCES AspNetRoles(Id) ON DELETE CASCADE,
    Code nvarchar(80) NOT NULL UNIQUE,
    Description nvarchar(500) NOT NULL,
    IsActive bit NOT NULL DEFAULT 1,
    CreatedAtUtc datetime2 NOT NULL,
    CreatedByUserId nvarchar(450) NULL,
    UpdatedAtUtc datetime2 NULL,
    UpdatedByUserId nvarchar(450) NULL
);
CREATE INDEX IX_PermissionAuditLogs_CreatedAtUtc_Id ON PermissionAuditLogs(CreatedAtUtc, Id);
CREATE INDEX IX_PermissionAuditLogs_SubjectUserId ON PermissionAuditLogs(SubjectUserId);
CREATE INDEX IX_PermissionAuditLogs_RoleId ON PermissionAuditLogs(RoleId);
EXEC(N'CREATE TRIGGER TR_AspNetUserRoles_ProtectSingleSuperAdmin ON AspNetUserRoles AFTER INSERT, UPDATE, DELETE AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @LockResult int;
    EXEC @LockResult = sys.sp_getapplock @Resource=N''SuperAdminMembership'', @LockMode=N''Exclusive'', @LockOwner=N''Transaction'', @LockTimeout=10000;
    IF @LockResult < 0 THROW 51003, ''Could not serialize SuperAdmin membership change.'', 1;
    IF EXISTS (SELECT 1 FROM deleted d JOIN AspNetRoles r ON r.Id=d.RoleId WHERE r.NormalizedName=N''SUPERADMIN'')
        THROW 51001, ''SuperAdmin membership is protected from ordinary changes.'', 1;
    IF (SELECT COUNT_BIG(*) FROM AspNetUserRoles ur JOIN AspNetRoles r ON r.Id=ur.RoleId WHERE r.NormalizedName=N''SUPERADMIN'') > 1
        THROW 51002, ''Only one SuperAdmin membership is allowed.'', 1;
END');
INSERT INTO Permissions(Code, ModuleName, Name)
SELECT seed.Code, seed.ModuleName, seed.Name FROM (VALUES
(N'Employees.View', N'Nhân viên', N'Xem'),
(N'Employees.Create', N'Nhân viên', N'Tạo'),
(N'Employees.Edit', N'Nhân viên', N'Cập nhật'),
(N'Employees.Delete', N'Nhân viên', N'Xóa'),
(N'Employees.Export', N'Nhân viên', N'Xuất Excel'),
(N'Education.View', N'Học vấn nhân viên', N'Xem'),
(N'Education.Create', N'Học vấn nhân viên', N'Tạo'),
(N'Education.Edit', N'Học vấn nhân viên', N'Cập nhật'),
(N'Education.Delete', N'Học vấn nhân viên', N'Xóa'),
(N'Candidates.View', N'Ứng viên', N'Xem'),
(N'Candidates.Create', N'Ứng viên', N'Tạo'),
(N'Candidates.Edit', N'Ứng viên', N'Cập nhật'),
(N'Candidates.Delete', N'Ứng viên', N'Xóa'),
(N'Candidates.Download', N'Ứng viên', N'Tải tài liệu'),
(N'Branches.View', N'Chi nhánh', N'Xem'),
(N'Branches.Create', N'Chi nhánh', N'Tạo'),
(N'Branches.Edit', N'Chi nhánh', N'Cập nhật'),
(N'Branches.Delete', N'Chi nhánh', N'Xóa'),
(N'Departments.View', N'Phòng ban', N'Xem'),
(N'Departments.Create', N'Phòng ban', N'Tạo'),
(N'Departments.Edit', N'Phòng ban', N'Cập nhật'),
(N'Departments.Delete', N'Phòng ban', N'Xóa'),
(N'Positions.View', N'Chức vụ', N'Xem'),
(N'Positions.Create', N'Chức vụ', N'Tạo'),
(N'Positions.Edit', N'Chức vụ', N'Cập nhật'),
(N'Positions.Delete', N'Chức vụ', N'Xóa'),
(N'Contracts.View', N'Hợp đồng', N'Xem'),
(N'Contracts.Download', N'Hợp đồng', N'Tải tài liệu'),
(N'Contracts.Create', N'Hợp đồng', N'Tạo'),
(N'Contracts.Edit', N'Hợp đồng', N'Cập nhật'),
(N'Contracts.Delete', N'Hợp đồng', N'Xóa'),
(N'Contracts.Cancel', N'Hợp đồng', N'Hủy'),
(N'Contracts.Renew', N'Hợp đồng', N'Gia hạn'),
(N'Contracts.Terminate', N'Hợp đồng', N'Chấm dứt'),
(N'Contracts.Export', N'Hợp đồng', N'Xuất Excel'),
(N'PersonalContracts.View', N'Hợp đồng cá nhân', N'Xem'),
(N'PersonalContracts.Download', N'Hợp đồng cá nhân', N'Tải tài liệu'),
(N'ContractTypes.View', N'Loại hợp đồng', N'Xem'),
(N'ContractTypes.Create', N'Loại hợp đồng', N'Tạo'),
(N'ContractTypes.Edit', N'Loại hợp đồng', N'Cập nhật'),
(N'ContractTypes.Delete', N'Loại hợp đồng', N'Xóa'),
(N'Profile.View', N'Hồ sơ cá nhân', N'Xem'),
(N'Profile.Create', N'Hồ sơ cá nhân', N'Tạo'),
(N'ProfileChanges.View', N'Yêu cầu sửa hồ sơ', N'Xem'),
(N'ProfileChanges.Approve', N'Yêu cầu sửa hồ sơ', N'Duyệt'),
(N'ProfileChanges.Reject', N'Yêu cầu sửa hồ sơ', N'Từ chối'),
(N'Shifts.View', N'Ca làm việc', N'Xem'),
(N'Shifts.Edit', N'Ca làm việc', N'Cập nhật'),
(N'Shifts.Delete', N'Ca làm việc', N'Xóa'),
(N'Shifts.Status', N'Ca làm việc', N'Đổi trạng thái'),
(N'SchedulePatterns.View', N'Mẫu lịch', N'Xem'),
(N'SchedulePatterns.Edit', N'Mẫu lịch', N'Cập nhật'),
(N'SchedulePatterns.Delete', N'Mẫu lịch', N'Xóa'),
(N'Schedules.View', N'Xếp lịch', N'Xem'),
(N'Schedules.Plan', N'Xếp lịch', N'Lập kế hoạch'),
(N'Schedules.Save', N'Xếp lịch', N'Lưu lịch'),
(N'Schedules.History', N'Xếp lịch', N'Xem lịch sử'),
(N'PersonalSchedule.View', N'Lịch cá nhân', N'Xem'),
(N'Leave.View', N'Đơn nghỉ phép', N'Xem'),
(N'Leave.Create', N'Đơn nghỉ phép', N'Tạo'),
(N'Leave.Approve', N'Đơn nghỉ phép', N'Duyệt'),
(N'Leave.Reject', N'Đơn nghỉ phép', N'Từ chối'),
(N'Leave.Cancel', N'Đơn nghỉ phép', N'Hủy'),
(N'Leave.Download', N'Đơn nghỉ phép', N'Tải tài liệu'),
(N'Overtime.View', N'Đơn tăng ca', N'Xem'),
(N'Overtime.Create', N'Đơn tăng ca', N'Tạo'),
(N'Overtime.Approve', N'Đơn tăng ca', N'Duyệt'),
(N'Overtime.Reject', N'Đơn tăng ca', N'Từ chối'),
(N'Overtime.Cancel', N'Đơn tăng ca', N'Hủy'),
(N'Overtime.Confirm', N'Đơn tăng ca', N'Xác nhận thực tế và tính lương'),
(N'Overtime.Download', N'Đơn tăng ca', N'Tải tài liệu'),
(N'Overtime.Export', N'Đơn tăng ca', N'Xuất Excel'),
(N'Overtime.Report', N'Đơn tăng ca', N'Tổng hợp'),
(N'LeaveTypes.View', N'Loại nghỉ', N'Xem'),
(N'LeaveTypes.Edit', N'Loại nghỉ', N'Cập nhật'),
(N'LeaveTypes.Delete', N'Loại nghỉ', N'Xóa'),
(N'LeaveBalances.View', N'Số dư phép', N'Xem'),
(N'LeaveBalances.Edit', N'Số dư phép', N'Cập nhật'),
(N'OvertimeTypes.View', N'Loại tăng ca', N'Xem'),
(N'OvertimeTypes.Edit', N'Loại tăng ca', N'Cập nhật'),
(N'OvertimeRates.View', N'Hệ số tăng ca', N'Xem'),
(N'OvertimeRates.Edit', N'Hệ số tăng ca', N'Cập nhật'),
(N'Holidays.View', N'Ngày lễ', N'Xem'),
(N'Holidays.Edit', N'Ngày lễ', N'Cập nhật'),
(N'AttendanceDevices.View', N'Thiết bị chấm công', N'Xem'),
(N'AttendanceDevices.Edit', N'Thiết bị chấm công', N'Cập nhật'),
(N'AttendanceMappings.View', N'Ánh xạ chấm công', N'Xem'),
(N'AttendanceMappings.Edit', N'Ánh xạ chấm công', N'Cập nhật'),
(N'AttendanceEvents.View', N'Sự kiện chấm công', N'Xem'),
(N'AttendanceEvents.Export', N'Sự kiện chấm công', N'Xuất Excel'),
(N'AttendanceEvents.Resolve', N'Sự kiện chấm công', N'Xử lý sự kiện'),
(N'AttendanceEvents.Reprocess', N'Sự kiện chấm công', N'Xử lý lại'),
(N'Notifications.View', N'Thông báo cá nhân', N'Xem'),
(N'Notifications.Edit', N'Thông báo cá nhân', N'Cập nhật'),
(N'Notifications.Subscribe', N'Thông báo cá nhân', N'Đăng ký thiết bị'),
(N'Accounts.View', N'Tài khoản', N'Xem'),
(N'Accounts.Create', N'Tài khoản', N'Tạo'),
(N'Accounts.Edit', N'Tài khoản', N'Cập nhật'),
(N'Accounts.Delete', N'Tài khoản', N'Xóa'),
(N'Dashboard.View', N'Tổng quan', N'Xem'),
(N'Dashboard.Manage', N'Tổng quan', N'Xem trang quản lý'),
(N'Administration.View', N'Quản trị hệ thống', N'Xem')
) seed(Code, ModuleName, Name)
WHERE NOT EXISTS (SELECT 1 FROM Permissions p WHERE p.Code=seed.Code);

INSERT INTO RolePermissions(RoleId, PermissionId, ScopeKind)
SELECT r.Id, p.Id, 1
FROM AspNetRoles r CROSS JOIN Permissions p
WHERE r.NormalizedName=N'ADMIN'
  AND LEFT(p.Code, CHARINDEX(N'.', p.Code)-1) IN
      (N'Employees',N'Education',N'Candidates',N'Contracts',N'PersonalContracts',N'ContractTypes',N'Profile',N'ProfileChanges',N'Shifts',N'SchedulePatterns',N'Schedules',N'PersonalSchedule',N'Leave',N'Overtime',N'LeaveTypes',N'LeaveBalances',N'OvertimeTypes',N'Notifications',N'Accounts',N'Dashboard')
  AND NOT EXISTS (SELECT 1 FROM RolePermissions rp WHERE rp.RoleId=r.Id AND rp.PermissionId=p.Id AND rp.ScopeKind=1 AND rp.BranchId IS NULL AND rp.DepartmentId IS NULL);

INSERT INTO RolePermissions(RoleId, PermissionId, ScopeKind)
SELECT r.Id, p.Id, 4
FROM AspNetRoles r CROSS JOIN Permissions p
WHERE r.NormalizedName=N'EMPLOYEE'
  AND p.Code IN (N'Profile.View',N'Profile.Create',N'PersonalContracts.View',N'PersonalContracts.Download',N'PersonalSchedule.View',N'Leave.View',N'Leave.Create',N'Leave.Cancel',N'Leave.Download',N'Overtime.View',N'Overtime.Create',N'Overtime.Cancel',N'Overtime.Download',N'Notifications.View',N'Notifications.Edit',N'Notifications.Subscribe')
  AND NOT EXISTS (SELECT 1 FROM RolePermissions rp WHERE rp.RoleId=r.Id AND rp.PermissionId=p.Id AND rp.ScopeKind=4 AND rp.BranchId IS NULL AND rp.DepartmentId IS NULL);
""");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Rollback migration này sẽ xóa dữ liệu phân quyền. Chỉ khôi phục từ backup sau khi đánh giá.");
}
