using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace NhatTanHRM.Migrations
{
    /// <inheritdoc />
    public partial class AddPayrollSettlement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PayrollPayments",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ReconcilesPaymentId = table.Column<long>(type: "bigint", nullable: true),
                    ResultId = table.Column<long>(type: "bigint", nullable: false),
                    RequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(38,18)", precision: 38, scale: 18, nullable: false),
                    PaidOn = table.Column<DateOnly>(type: "date", nullable: false),
                    Method = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    TransactionCode = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ReceiptFileName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ReceiptOriginalName = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PayrollPayments", x => x.Id);
                    table.CheckConstraint("CK_PayrollPayment_Amount", "[Amount]>0 AND [Status] BETWEEN 0 AND 2 AND [Method] IN (0,1)");
                    table.ForeignKey(
                        name: "FK_PayrollPayments_PayrollEmployeeResults_ResultId",
                        column: x => x.ResultId,
                        principalTable: "PayrollEmployeeResults",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PayrollPayments_PayrollPayments_ReconcilesPaymentId",
                        column: x => x.ReconcilesPaymentId,
                        principalTable: "PayrollPayments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PayrollPayslips",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ResultId = table.Column<long>(type: "bigint", nullable: false),
                    ReleasedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ReleasedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    AcknowledgedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    IsSuperseded = table.Column<bool>(type: "bit", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PayrollPayslips", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PayrollPayslips_PayrollEmployeeResults_ResultId",
                        column: x => x.ResultId,
                        principalTable: "PayrollEmployeeResults",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PayrollPayslipInquiries",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PayslipId = table.Column<long>(type: "bigint", nullable: false),
                    RequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Question = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Response = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    RespondedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    RespondedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PayrollPayslipInquiries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PayrollPayslipInquiries_PayrollPayslips_PayslipId",
                        column: x => x.PayslipId,
                        principalTable: "PayrollPayslips",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "AuthV2Permissions",
                columns: new[] { "Id", "ActionCode", "ActionType", "Category", "Code", "CodeNormalized", "DefaultEligible", "Description", "IsActive", "ModuleCode", "SortOrder" },
                values: new object[,]
                {
                    { 216, "View", (byte)1, (byte)1, "PersonalPayroll.View", "PERSONALPAYROLL.VIEW", true, "PersonalPayroll.View (Cá nhân)", true, "PersonalPayroll", 216 },
                    { 217, "Download", (byte)5, (byte)1, "PersonalPayroll.Download", "PERSONALPAYROLL.DOWNLOAD", true, "PersonalPayroll.Download (Cá nhân)", true, "PersonalPayroll", 217 },
                    { 218, "Acknowledge", (byte)5, (byte)1, "PersonalPayroll.Acknowledge", "PERSONALPAYROLL.ACKNOWLEDGE", true, "PersonalPayroll.Acknowledge (Cá nhân)", true, "PersonalPayroll", 218 },
                    { 219, "Inquiry", (byte)5, (byte)1, "PersonalPayroll.Inquiry", "PERSONALPAYROLL.INQUIRY", true, "PersonalPayroll.Inquiry (Cá nhân)", true, "PersonalPayroll", 219 },
                    { 220, "Inquiries", (byte)5, (byte)2, "Payroll.Inquiries", "PAYROLL.INQUIRIES", true, "Payroll.Inquiries (Quản lý)", true, "Payroll", 220 },
                    { 221, "Overview", (byte)5, (byte)2, "Payroll.Overview", "PAYROLL.OVERVIEW", true, "Payroll.Overview (Quản lý)", true, "Payroll", 221 }
                });

            migrationBuilder.InsertData(
                table: "AuthV2PermissionDependencies",
                columns: new[] { "PermissionId", "RequiredPermissionId" },
                values: new object[] { 217, 216 });

            migrationBuilder.CreateIndex(
                name: "IX_PayrollPayments_ReconcilesPaymentId",
                table: "PayrollPayments",
                column: "ReconcilesPaymentId",
                unique: true,
                filter: "[ReconcilesPaymentId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PayrollPayments_RequestId",
                table: "PayrollPayments",
                column: "RequestId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PayrollPayments_ResultId_TransactionCode",
                table: "PayrollPayments",
                columns: new[] { "ResultId", "TransactionCode" },
                unique: true,
                filter: "[TransactionCode] IS NOT NULL AND [Status]=0");

            migrationBuilder.CreateIndex(
                name: "IX_PayrollPayslipInquiries_PayslipId_RequestId",
                table: "PayrollPayslipInquiries",
                columns: new[] { "PayslipId", "RequestId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PayrollPayslips_ResultId",
                table: "PayrollPayslips",
                column: "ResultId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PayrollPayments");

            migrationBuilder.DropTable(
                name: "PayrollPayslipInquiries");

            migrationBuilder.DropTable(
                name: "PayrollPayslips");

            migrationBuilder.DeleteData(
                table: "AuthV2PermissionDependencies",
                keyColumns: new[] { "PermissionId", "RequiredPermissionId" },
                keyValues: new object[] { 217, 216 });

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 218);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 219);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 220);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 221);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 216);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 217);
        }
    }
}
