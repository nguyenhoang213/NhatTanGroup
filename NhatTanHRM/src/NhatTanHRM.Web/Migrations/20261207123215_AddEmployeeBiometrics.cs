using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace NhatTanHRM.Migrations
{
    /// <inheritdoc />
    public partial class AddEmployeeBiometrics : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BiometricAudits",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OperationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmployeeId = table.Column<int>(type: "int", nullable: false),
                    DeviceId = table.Column<int>(type: "int", nullable: false),
                    FingerSlot = table.Column<int>(type: "int", nullable: false),
                    ActorUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Action = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    State = table.Column<string>(type: "nvarchar(48)", maxLength: 48, nullable: false),
                    Message = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    At = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BiometricAudits", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "BiometricDeviceCapabilities",
                columns: table => new
                {
                    DeviceId = table.Column<int>(type: "int", nullable: false),
                    CaptureSupported = table.Column<bool>(type: "bit", nullable: false),
                    EnrollmentSupported = table.Column<bool>(type: "bit", nullable: false),
                    DeleteSupported = table.Column<bool>(type: "bit", nullable: false),
                    OverwriteSupported = table.Column<bool>(type: "bit", nullable: false),
                    FaceCaptureSupported = table.Column<bool>(type: "bit", nullable: false),
                    FaceEnrollmentSupported = table.Column<bool>(type: "bit", nullable: false),
                    FaceDeleteSupported = table.Column<bool>(type: "bit", nullable: false),
                    FaceModelSupported = table.Column<bool>(type: "bit", nullable: false),
                    EnrollmentMode = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Online = table.Column<bool>(type: "bit", nullable: false),
                    FingerMin = table.Column<int>(type: "int", nullable: false),
                    FingerMax = table.Column<int>(type: "int", nullable: false),
                    Model = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Firmware = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    CompatibilityKey = table.Column<string>(type: "nvarchar(240)", maxLength: 240, nullable: false),
                    Message = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    CheckedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BiometricDeviceCapabilities", x => x.DeviceId);
                    table.ForeignKey(
                        name: "FK_BiometricDeviceCapabilities_AttendanceDevices_DeviceId",
                        column: x => x.DeviceId,
                        principalTable: "AttendanceDevices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BiometricOperations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClientRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActorUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    EmployeeId = table.Column<int>(type: "int", nullable: false),
                    DeviceId = table.Column<int>(type: "int", nullable: false),
                    DeviceEmployeeCode = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    FingerSlot = table.Column<int>(type: "int", nullable: false),
                    CaptureOperationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ParentOperationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AutoDispatch = table.Column<bool>(type: "bit", nullable: false),
                    DeleteAll = table.Column<bool>(type: "bit", nullable: false),
                    NativeMutationStarted = table.Column<bool>(type: "bit", nullable: false),
                    NextAttemptAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LeaseDeviceId = table.Column<int>(type: "int", nullable: true),
                    ConfirmOverwrite = table.Column<bool>(type: "bit", nullable: false),
                    ExpectedRevision = table.Column<int>(type: "int", nullable: false),
                    TimeoutSeconds = table.Column<int>(type: "int", nullable: false),
                    State = table.Column<string>(type: "nvarchar(48)", maxLength: 48, nullable: false),
                    Message = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Quality = table.Column<int>(type: "int", nullable: true),
                    TemplateBytes = table.Column<int>(type: "int", nullable: false),
                    CompatibilityKey = table.Column<string>(type: "nvarchar(240)", maxLength: 240, nullable: false),
                    PendingEncryptedTemplate = table.Column<byte[]>(type: "varbinary(max)", maxLength: 2097152, nullable: true),
                    CancelRequested = table.Column<bool>(type: "bit", nullable: false),
                    DataFormat = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    WorkerInstanceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeviceGeneration = table.Column<long>(type: "bigint", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BiometricOperations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BiometricOperations_AttendanceDevices_DeviceId",
                        column: x => x.DeviceId,
                        principalTable: "AttendanceDevices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BiometricOperations_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "Employees",
                        principalColumn: "EmployeeID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "EmployeeBiometricTemplates",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EmployeeId = table.Column<int>(type: "int", nullable: false),
                    FingerSlot = table.Column<int>(type: "int", nullable: false),
                    DataFormat = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    SourceDeviceId = table.Column<int>(type: "int", nullable: false),
                    CompatibilityKey = table.Column<string>(type: "nvarchar(240)", maxLength: 240, nullable: false),
                    EncryptedTemplate = table.Column<byte[]>(type: "varbinary(max)", maxLength: 2097152, nullable: false),
                    TemplateBytes = table.Column<int>(type: "int", nullable: false),
                    Quality = table.Column<int>(type: "int", nullable: true),
                    Revision = table.Column<int>(type: "int", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletionRequested = table.Column<bool>(type: "bit", nullable: false),
                    RegisteredAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RegisteredBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EmployeeBiometricTemplates", x => x.Id);
                    table.CheckConstraint("CK_EmployeeBiometricTemplates_Slot", "[FingerSlot] BETWEEN 0 AND 10");
                    table.ForeignKey(
                        name: "FK_EmployeeBiometricTemplates_AttendanceDevices_SourceDeviceId",
                        column: x => x.SourceDeviceId,
                        principalTable: "AttendanceDevices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EmployeeBiometricTemplates_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "Employees",
                        principalColumn: "EmployeeID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BiometricDeviceSyncs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TemplateId = table.Column<long>(type: "bigint", nullable: false),
                    DeviceId = table.Column<int>(type: "int", nullable: false),
                    DeviceEmployeeCode = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Revision = table.Column<int>(type: "int", nullable: false),
                    State = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    VerifiedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    EncryptedVerifiedTemplate = table.Column<byte[]>(type: "varbinary(max)", maxLength: 2097152, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BiometricDeviceSyncs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BiometricDeviceSyncs_AttendanceDevices_DeviceId",
                        column: x => x.DeviceId,
                        principalTable: "AttendanceDevices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BiometricDeviceSyncs_EmployeeBiometricTemplates_TemplateId",
                        column: x => x.TemplateId,
                        principalTable: "EmployeeBiometricTemplates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "AuthV2Permissions",
                columns: new[] { "Id", "ActionCode", "ActionType", "Category", "Code", "CodeNormalized", "DefaultEligible", "Description", "IsActive", "ModuleCode", "SortOrder" },
                values: new object[,]
                {
                    { 233, "View", (byte)1, (byte)2, "Biometrics.View", "BIOMETRICS.VIEW", false, "Biometrics.View (Quản lý)", true, "Biometrics", 233 },
                    { 234, "Register", (byte)5, (byte)2, "Biometrics.Register", "BIOMETRICS.REGISTER", false, "Biometrics.Register (Quản lý)", true, "Biometrics", 234 },
                    { 235, "Delete", (byte)4, (byte)2, "Biometrics.Delete", "BIOMETRICS.DELETE", false, "Biometrics.Delete (Quản lý)", true, "Biometrics", 235 },
                    { 236, "Sync", (byte)5, (byte)2, "Biometrics.Sync", "BIOMETRICS.SYNC", false, "Biometrics.Sync (Quản lý)", true, "Biometrics", 236 },
                    { 237, "History", (byte)5, (byte)2, "Biometrics.History", "BIOMETRICS.HISTORY", false, "Biometrics.History (Quản lý)", true, "Biometrics", 237 }
                });

            migrationBuilder.InsertData(
                table: "AuthV2PermissionDependencies",
                columns: new[] { "PermissionId", "RequiredPermissionId" },
                values: new object[,]
                {
                    { 234, 233 },
                    { 235, 233 },
                    { 236, 233 },
                    { 237, 233 }
                });

            migrationBuilder.CreateIndex(
                name: "IX_BiometricAudits_EmployeeId_At",
                table: "BiometricAudits",
                columns: new[] { "EmployeeId", "At" });

            migrationBuilder.CreateIndex(
                name: "IX_BiometricAudits_OperationId",
                table: "BiometricAudits",
                column: "OperationId");

            migrationBuilder.CreateIndex(
                name: "IX_BiometricDeviceSyncs_DeviceId",
                table: "BiometricDeviceSyncs",
                column: "DeviceId");

            migrationBuilder.CreateIndex(
                name: "IX_BiometricDeviceSyncs_TemplateId_DeviceId",
                table: "BiometricDeviceSyncs",
                columns: new[] { "TemplateId", "DeviceId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BiometricOperations_ActorUserId_ClientRequestId",
                table: "BiometricOperations",
                columns: new[] { "ActorUserId", "ClientRequestId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BiometricOperations_AutoDispatch_State_NextAttemptAt",
                table: "BiometricOperations",
                columns: new[] { "AutoDispatch", "State", "NextAttemptAt" });

            migrationBuilder.CreateIndex(
                name: "IX_BiometricOperations_DeviceId",
                table: "BiometricOperations",
                column: "DeviceId");

            migrationBuilder.CreateIndex(
                name: "IX_BiometricOperations_EmployeeId",
                table: "BiometricOperations",
                column: "EmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_BiometricOperations_LeaseDeviceId",
                table: "BiometricOperations",
                column: "LeaseDeviceId",
                unique: true,
                filter: "[LeaseDeviceId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_BiometricOperations_ParentOperationId_DeviceId_Kind",
                table: "BiometricOperations",
                columns: new[] { "ParentOperationId", "DeviceId", "Kind" },
                unique: true,
                filter: "[ParentOperationId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_BiometricOperations_State_CreatedAt",
                table: "BiometricOperations",
                columns: new[] { "State", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeBiometricTemplates_EmployeeId_FingerSlot",
                table: "EmployeeBiometricTemplates",
                columns: new[] { "EmployeeId", "FingerSlot" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeBiometricTemplates_SourceDeviceId",
                table: "EmployeeBiometricTemplates",
                column: "SourceDeviceId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BiometricAudits");

            migrationBuilder.DropTable(
                name: "BiometricDeviceCapabilities");

            migrationBuilder.DropTable(
                name: "BiometricDeviceSyncs");

            migrationBuilder.DropTable(
                name: "BiometricOperations");

            migrationBuilder.DropTable(
                name: "EmployeeBiometricTemplates");

            migrationBuilder.DeleteData(
                table: "AuthV2PermissionDependencies",
                keyColumns: new[] { "PermissionId", "RequiredPermissionId" },
                keyValues: new object[] { 234, 233 });

            migrationBuilder.DeleteData(
                table: "AuthV2PermissionDependencies",
                keyColumns: new[] { "PermissionId", "RequiredPermissionId" },
                keyValues: new object[] { 235, 233 });

            migrationBuilder.DeleteData(
                table: "AuthV2PermissionDependencies",
                keyColumns: new[] { "PermissionId", "RequiredPermissionId" },
                keyValues: new object[] { 236, 233 });

            migrationBuilder.DeleteData(
                table: "AuthV2PermissionDependencies",
                keyColumns: new[] { "PermissionId", "RequiredPermissionId" },
                keyValues: new object[] { 237, 233 });

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 233);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 234);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 235);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 236);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 237);
        }
    }
}
