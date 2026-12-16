using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using NhatTanHRM.Data;

namespace NhatTanHRM.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261201000000_AddPermissionCatalogMetadata")]
public sealed class AddPermissionCatalogMetadata : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>("ModuleCode", "Permissions", type: "nvarchar(80)", maxLength: 80, nullable: false, defaultValue: "");
        migrationBuilder.AddColumn<string>("ActionCode", "Permissions", type: "nvarchar(80)", maxLength: 80, nullable: false, defaultValue: "");
        migrationBuilder.AddColumn<string>("ActionType", "Permissions", type: "nvarchar(12)", maxLength: 12, nullable: false, defaultValue: "Custom");
        migrationBuilder.AddColumn<int>("SortOrder", "Permissions", type: "int", nullable: false, defaultValue: 0);
        migrationBuilder.Sql("""
UPDATE p SET ModuleCode=v.ModuleCode, ActionType=v.ActionType, ActionCode=v.ActionCode, SortOrder=v.SortOrder FROM Permissions p JOIN (VALUES
(N'Employees.View',N'Employees',N'View',N'View',1),
(N'Employees.Create',N'Employees',N'Create',N'Create',2),
(N'Employees.Edit',N'Employees',N'Update',N'Edit',3),
(N'Employees.Delete',N'Employees',N'Delete',N'Delete',4),
(N'Employees.Export',N'Employees',N'Custom',N'Export',5),
(N'Education.View',N'Education',N'View',N'View',6),
(N'Education.Create',N'Education',N'Create',N'Create',7),
(N'Education.Edit',N'Education',N'Update',N'Edit',8),
(N'Education.Delete',N'Education',N'Delete',N'Delete',9),
(N'Candidates.View',N'Candidates',N'View',N'View',10),
(N'Candidates.Create',N'Candidates',N'Create',N'Create',11),
(N'Candidates.Edit',N'Candidates',N'Update',N'Edit',12),
(N'Candidates.Delete',N'Candidates',N'Delete',N'Delete',13),
(N'Candidates.Download',N'Candidates',N'Custom',N'Download',14),
(N'Branches.View',N'Branches',N'View',N'View',15),
(N'Branches.Create',N'Branches',N'Create',N'Create',16),
(N'Branches.Edit',N'Branches',N'Update',N'Edit',17),
(N'Branches.Delete',N'Branches',N'Delete',N'Delete',18),
(N'Departments.View',N'Departments',N'View',N'View',19),
(N'Departments.Create',N'Departments',N'Create',N'Create',20),
(N'Departments.Edit',N'Departments',N'Update',N'Edit',21),
(N'Departments.Delete',N'Departments',N'Delete',N'Delete',22),
(N'Positions.View',N'Positions',N'View',N'View',23),
(N'Positions.Create',N'Positions',N'Create',N'Create',24),
(N'Positions.Edit',N'Positions',N'Update',N'Edit',25),
(N'Positions.Delete',N'Positions',N'Delete',N'Delete',26),
(N'Contracts.View',N'Contracts',N'View',N'View',27),
(N'Contracts.Download',N'Contracts',N'Custom',N'Download',28),
(N'Contracts.Create',N'Contracts',N'Create',N'Create',29),
(N'Contracts.Edit',N'Contracts',N'Update',N'Edit',30),
(N'Contracts.Delete',N'Contracts',N'Delete',N'Delete',31),
(N'Contracts.Cancel',N'Contracts',N'Custom',N'Cancel',32),
(N'Contracts.Renew',N'Contracts',N'Custom',N'Renew',33),
(N'Contracts.Terminate',N'Contracts',N'Custom',N'Terminate',34),
(N'Contracts.Export',N'Contracts',N'Custom',N'Export',35),
(N'PersonalContracts.View',N'PersonalContracts',N'View',N'View',36),
(N'PersonalContracts.Download',N'PersonalContracts',N'Custom',N'Download',37),
(N'ContractTypes.View',N'ContractTypes',N'View',N'View',38),
(N'ContractTypes.Create',N'ContractTypes',N'Create',N'Create',39),
(N'ContractTypes.Edit',N'ContractTypes',N'Update',N'Edit',40),
(N'ContractTypes.Delete',N'ContractTypes',N'Delete',N'Delete',41),
(N'Profile.View',N'Profile',N'View',N'View',42),
(N'Profile.Create',N'Profile',N'Create',N'Create',43),
(N'ProfileChanges.View',N'ProfileChanges',N'View',N'View',44),
(N'ProfileChanges.Approve',N'ProfileChanges',N'Custom',N'Approve',45),
(N'ProfileChanges.Reject',N'ProfileChanges',N'Custom',N'Reject',46),
(N'Shifts.View',N'Shifts',N'View',N'View',47),
(N'Shifts.Edit',N'Shifts',N'Update',N'Edit',48),
(N'Shifts.Delete',N'Shifts',N'Delete',N'Delete',49),
(N'Shifts.Status',N'Shifts',N'Custom',N'Status',50),
(N'SchedulePatterns.View',N'SchedulePatterns',N'View',N'View',51),
(N'SchedulePatterns.Edit',N'SchedulePatterns',N'Update',N'Edit',52),
(N'SchedulePatterns.Delete',N'SchedulePatterns',N'Delete',N'Delete',53),
(N'Schedules.View',N'Schedules',N'View',N'View',54),
(N'Schedules.Plan',N'Schedules',N'Custom',N'Plan',55),
(N'Schedules.Save',N'Schedules',N'Custom',N'Save',56),
(N'Schedules.History',N'Schedules',N'Custom',N'History',57),
(N'PersonalSchedule.View',N'PersonalSchedule',N'View',N'View',58),
(N'Leave.View',N'Leave',N'View',N'View',59),
(N'Leave.Create',N'Leave',N'Create',N'Create',60),
(N'Leave.Approve',N'Leave',N'Custom',N'Approve',61),
(N'Leave.Reject',N'Leave',N'Custom',N'Reject',62),
(N'Leave.Cancel',N'Leave',N'Custom',N'Cancel',63),
(N'Leave.Download',N'Leave',N'Custom',N'Download',64),
(N'Overtime.View',N'Overtime',N'View',N'View',65),
(N'Overtime.Create',N'Overtime',N'Create',N'Create',66),
(N'Overtime.Approve',N'Overtime',N'Custom',N'Approve',67),
(N'Overtime.Reject',N'Overtime',N'Custom',N'Reject',68),
(N'Overtime.Cancel',N'Overtime',N'Custom',N'Cancel',69),
(N'Overtime.Confirm',N'Overtime',N'Custom',N'Confirm',70),
(N'Overtime.Download',N'Overtime',N'Custom',N'Download',71),
(N'Overtime.Export',N'Overtime',N'Custom',N'Export',72),
(N'Overtime.Report',N'Overtime',N'Custom',N'Report',73),
(N'LeaveTypes.View',N'LeaveTypes',N'View',N'View',74),
(N'LeaveTypes.Edit',N'LeaveTypes',N'Update',N'Edit',75),
(N'LeaveTypes.Delete',N'LeaveTypes',N'Delete',N'Delete',76),
(N'LeaveBalances.View',N'LeaveBalances',N'View',N'View',77),
(N'LeaveBalances.Edit',N'LeaveBalances',N'Update',N'Edit',78),
(N'OvertimeTypes.View',N'OvertimeTypes',N'View',N'View',79),
(N'OvertimeTypes.Edit',N'OvertimeTypes',N'Update',N'Edit',80),
(N'OvertimeRates.View',N'OvertimeRates',N'View',N'View',81),
(N'OvertimeRates.Edit',N'OvertimeRates',N'Update',N'Edit',82),
(N'Holidays.View',N'Holidays',N'View',N'View',83),
(N'Holidays.Edit',N'Holidays',N'Update',N'Edit',84),
(N'AttendanceDevices.View',N'AttendanceDevices',N'View',N'View',85),
(N'AttendanceDevices.Edit',N'AttendanceDevices',N'Update',N'Edit',86),
(N'AttendanceMappings.View',N'AttendanceMappings',N'View',N'View',87),
(N'AttendanceMappings.Edit',N'AttendanceMappings',N'Update',N'Edit',88),
(N'AttendanceEvents.View',N'AttendanceEvents',N'View',N'View',89),
(N'AttendanceEvents.Export',N'AttendanceEvents',N'Custom',N'Export',90),
(N'AttendanceEvents.Resolve',N'AttendanceEvents',N'Custom',N'Resolve',91),
(N'AttendanceEvents.Reprocess',N'AttendanceEvents',N'Custom',N'Reprocess',92),
(N'Notifications.View',N'Notifications',N'View',N'View',93),
(N'Notifications.Edit',N'Notifications',N'Update',N'Edit',94),
(N'Notifications.Subscribe',N'Notifications',N'Custom',N'Subscribe',95),
(N'Accounts.View',N'Accounts',N'View',N'View',96),
(N'Accounts.Create',N'Accounts',N'Create',N'Create',97),
(N'Accounts.Edit',N'Accounts',N'Update',N'Edit',98),
(N'Accounts.Delete',N'Accounts',N'Delete',N'Delete',99),
(N'Dashboard.View',N'Dashboard',N'View',N'View',100),
(N'Dashboard.Manage',N'Dashboard',N'Custom',N'Manage',101),
(N'Administration.View',N'Administration',N'View',N'View',102)
) v(Code,ModuleCode,ActionType,ActionCode,SortOrder) ON p.Code=v.Code;
""");
        // Preserve unexpected database permissions without guessing their module or action.
        migrationBuilder.Sql("UPDATE Permissions SET ModuleCode = N'Unmapped', ActionCode = LEFT(Code, 80), ActionType = N'Custom' WHERE ModuleCode = N'';");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn("ModuleCode", "Permissions");
        migrationBuilder.DropColumn("ActionCode", "Permissions");
        migrationBuilder.DropColumn("ActionType", "Permissions");
        migrationBuilder.DropColumn("SortOrder", "Permissions");
    }
}
