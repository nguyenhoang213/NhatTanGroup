using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NhatTanCard.Migrations
{
    /// <inheritdoc />
    public partial class RedesignElectronicDocumentsAndCommissions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "DocumentId",
                table: "ElectronicTrades",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "Posted",
                table: "ElectronicTrades",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "RateOverride",
                table: "ElectronicTrades",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "Active",
                table: "ElectronicRates",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "EffectiveTo",
                table: "ElectronicRates",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CarrierId",
                table: "ElectronicProducts",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "AllowDebt",
                table: "ElectronicPartners",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "SharedPartnerId",
                table: "ElectronicPartners",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CommissionPolicies",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CompanyId = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    CustomerId = table.Column<int>(type: "int", nullable: true),
                    ProductId = table.Column<int>(type: "int", nullable: true),
                    CarrierId = table.Column<int>(type: "int", nullable: true),
                    From = table.Column<DateOnly>(type: "date", nullable: false),
                    To = table.Column<DateOnly>(type: "date", nullable: true),
                    Basis = table.Column<int>(type: "int", nullable: false),
                    Mode = table.Column<int>(type: "int", nullable: false),
                    Period = table.Column<int>(type: "int", nullable: false),
                    Rate = table.Column<decimal>(type: "decimal(28,6)", precision: 28, scale: 6, nullable: false),
                    Progressive = table.Column<bool>(type: "bit", nullable: false),
                    Tiers = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Active = table.Column<bool>(type: "bit", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CommissionPolicies", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CommissionPolicies_Carriers_CarrierId",
                        column: x => x.CarrierId,
                        principalTable: "Carriers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CommissionPolicies_Companies_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "Companies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CommissionPolicies_ElectronicPartners_CustomerId",
                        column: x => x.CustomerId,
                        principalTable: "ElectronicPartners",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CommissionPolicies_ElectronicProducts_ProductId",
                        column: x => x.ProductId,
                        principalTable: "ElectronicProducts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CommissionSettlements",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CompanyId = table.Column<int>(type: "int", nullable: false),
                    CustomerId = table.Column<int>(type: "int", nullable: false),
                    RequestKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    From = table.Column<DateOnly>(type: "date", nullable: false),
                    To = table.Column<DateOnly>(type: "date", nullable: false),
                    Nominal = table.Column<decimal>(type: "decimal(28,6)", precision: 28, scale: 6, nullable: false),
                    Revenue = table.Column<decimal>(type: "decimal(28,6)", precision: 28, scale: 6, nullable: false),
                    Automatic = table.Column<decimal>(type: "decimal(28,6)", precision: 28, scale: 6, nullable: false),
                    Adjustment = table.Column<decimal>(type: "decimal(28,6)", precision: 28, scale: 6, nullable: false),
                    PolicySnapshot = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    TransactionSnapshot = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ClosedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ClosedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    PaymentCount = table.Column<int>(type: "int", nullable: false),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CommissionSettlements", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CommissionSettlements_Companies_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "Companies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CommissionSettlements_ElectronicPartners_CustomerId",
                        column: x => x.CustomerId,
                        principalTable: "ElectronicPartners",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ElectronicDocuments",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CompanyId = table.Column<int>(type: "int", nullable: false),
                    PartnerId = table.Column<int>(type: "int", nullable: false),
                    Outgoing = table.Column<bool>(type: "bit", nullable: false),
                    RequestKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Number = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Reference = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    PostedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    VoidReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    VoidedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    VoidedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ElectronicDocuments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ElectronicDocuments_Companies_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "Companies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ElectronicDocuments_ElectronicPartners_PartnerId",
                        column: x => x.PartnerId,
                        principalTable: "ElectronicPartners",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ElectronicReturns",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CompanyId = table.Column<int>(type: "int", nullable: false),
                    RequestKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OriginalId = table.Column<int>(type: "int", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Quantity = table.Column<long>(type: "bigint", nullable: false),
                    Nominal = table.Column<decimal>(type: "decimal(28,6)", precision: 28, scale: 6, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(28,6)", precision: 28, scale: 6, nullable: false),
                    Cost = table.Column<decimal>(type: "decimal(28,6)", precision: 28, scale: 6, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Voided = table.Column<bool>(type: "bit", nullable: false),
                    VoidedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    VoidedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    VoidReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ElectronicReturns", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ElectronicReturns_ElectronicTrades_OriginalId",
                        column: x => x.OriginalId,
                        principalTable: "ElectronicTrades",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CommissionAdjustments",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CompanyId = table.Column<int>(type: "int", nullable: false),
                    CustomerId = table.Column<int>(type: "int", nullable: false),
                    RequestKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    PeriodFrom = table.Column<DateOnly>(type: "date", nullable: true),
                    PeriodTo = table.Column<DateOnly>(type: "date", nullable: true),
                    Amount = table.Column<decimal>(type: "decimal(28,6)", precision: 28, scale: 6, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    SourceSettlementId = table.Column<int>(type: "int", nullable: true),
                    AppliedSettlementId = table.Column<int>(type: "int", nullable: true),
                    TransactionSnapshot = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CommissionAdjustments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CommissionAdjustments_CommissionSettlements_AppliedSettlementId",
                        column: x => x.AppliedSettlementId,
                        principalTable: "CommissionSettlements",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CommissionAdjustments_CommissionSettlements_SourceSettlementId",
                        column: x => x.SourceSettlementId,
                        principalTable: "CommissionSettlements",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CommissionAdjustments_ElectronicPartners_CustomerId",
                        column: x => x.CustomerId,
                        principalTable: "ElectronicPartners",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CommissionPayments",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CompanyId = table.Column<int>(type: "int", nullable: false),
                    SettlementId = table.Column<int>(type: "int", nullable: false),
                    RequestKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Mode = table.Column<int>(type: "int", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(28,6)", precision: 28, scale: 6, nullable: false),
                    FundId = table.Column<int>(type: "int", nullable: true),
                    Reference = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CommissionPayments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CommissionPayments_CommissionSettlements_SettlementId",
                        column: x => x.SettlementId,
                        principalTable: "CommissionSettlements",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CommissionPayments_ElectronicFunds_FundId",
                        column: x => x.FundId,
                        principalTable: "ElectronicFunds",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ElectronicDocumentChanges",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    DocumentId = table.Column<int>(type: "int", nullable: false),
                    CompanyId = table.Column<int>(type: "int", nullable: false),
                    Actor = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    At = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Action = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Before = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    After = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ElectronicDocumentChanges", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ElectronicDocumentChanges_ElectronicDocuments_DocumentId",
                        column: x => x.DocumentId,
                        principalTable: "ElectronicDocuments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ElectronicAllocationReturns",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AllocationId = table.Column<int>(type: "int", nullable: false),
                    ReturnId = table.Column<int>(type: "int", nullable: false),
                    Quantity = table.Column<long>(type: "bigint", nullable: false),
                    Cost = table.Column<decimal>(type: "decimal(28,6)", precision: 28, scale: 6, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ElectronicAllocationReturns", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ElectronicAllocationReturns_ElectronicAllocations_AllocationId",
                        column: x => x.AllocationId,
                        principalTable: "ElectronicAllocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ElectronicAllocationReturns_ElectronicReturns_ReturnId",
                        column: x => x.ReturnId,
                        principalTable: "ElectronicReturns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            // Convert the legacy one-row ledger without changing a trade ID, amount, or FIFO allocation.
            var backfill = """
                SET IDENTITY_INSERT [ElectronicDocuments] ON;
                INSERT INTO [ElectronicDocuments]
                    ([Id], [CompanyId], [PartnerId], [Outgoing], [RequestKey], [Number], [Date], [Reference], [Note],
                     [Status], [CreatedBy], [CreatedAt], [UpdatedBy], [UpdatedAt], [PostedAt], [VoidReason], [VoidedBy], [VoidedAt])
                SELECT [Id], [CompanyId], [PartnerId], [Outgoing], [RequestKey],
                    CONCAT(CASE WHEN [Outgoing] = 1 THEN N'EX-' ELSE N'EN-' END, CONVERT(char(6), [Date], 112), N'-', [Id]),
                    [Date], [Reference], [Note], CASE WHEN [Voided] = 1 THEN 2 ELSE 1 END,
                    [CreatedBy], [CreatedAt], [CreatedBy], [CreatedAt], [CreatedAt], [VoidReason], [VoidedBy], [VoidedAt]
                FROM [ElectronicTrades];
                SET IDENTITY_INSERT [ElectronicDocuments] OFF;
                UPDATE [ElectronicTrades] SET [DocumentId] = [Id], [Posted] = 1;

                -- Master partner identities are shared; electronic IDs continue to identify company-specific accounts.
                DECLARE @id int, @code nvarchar(30), @name nvarchar(150), @kind int, @shared int,
                        @candidate nvarchar(30), @suffix int;
                DECLARE partners_cursor CURSOR LOCAL FAST_FORWARD FOR
                    SELECT [Id], [Code], [Name], [Kind] FROM [ElectronicPartners] ORDER BY [Id];
                OPEN partners_cursor;
                FETCH NEXT FROM partners_cursor INTO @id, @code, @name, @kind;
                WHILE @@FETCH_STATUS = 0
                BEGIN
                    SET @shared = NULL;
                    SELECT TOP (1) @shared = [Id] FROM [Partners] WHERE [Code] = @code AND [Name] = @name ORDER BY [Id];
                    IF @shared IS NULL
                        SELECT TOP (1) @shared = [SharedPartnerId] FROM [ElectronicPartners]
                        WHERE [Code] = @code AND [Name] = @name AND [SharedPartnerId] IS NOT NULL ORDER BY [Id];
                    IF @shared IS NULL
                    BEGIN
                        SET @candidate = @code;
                        SET @suffix = 0;
                        WHILE EXISTS (SELECT 1 FROM [Partners] WHERE [Code] = @candidate)
                        BEGIN
                            SET @suffix += 1;
                            SET @candidate = CONCAT(N'EC-', @id, N'-', @suffix);
                        END;
                        INSERT INTO [Partners] ([Code], [Name], [Kind]) VALUES (@candidate, @name, @kind);
                        SET @shared = CONVERT(int, SCOPE_IDENTITY());
                    END
                    ELSE
                        UPDATE [Partners] SET [Kind] = [Kind] | @kind WHERE [Id] = @shared;
                    UPDATE [ElectronicPartners] SET [SharedPartnerId] = @shared WHERE [Id] = @id;
                    FETCH NEXT FROM partners_cursor INTO @id, @code, @name, @kind;
                END;
                CLOSE partners_cursor;
                DEALLOCATE partners_cursor;

                INSERT INTO [Carriers] ([Name], [Active], [SortOrder])
                    SELECT DISTINCT ep.[Carrier], 1, 100 FROM [ElectronicProducts] ep
                    WHERE NOT EXISTS (SELECT 1 FROM [Carriers] c WHERE c.[Name] = ep.[Carrier]);
                UPDATE ep SET [CarrierId] = c.[Id] FROM [ElectronicProducts] ep JOIN [Carriers] c ON c.[Name] = ep.[Carrier];
                """;
            // Compile only after the preceding ALTER statements have created the new columns.
            // This also makes the generated review script valid when sqlcmd executes a whole batch.
            migrationBuilder.Sql("EXEC(N'" + backfill.Replace("'", "''") + "');");
            migrationBuilder.AlterColumn<int>(name: "DocumentId", table: "ElectronicTrades", type: "int", nullable: false,
                oldClrType: typeof(int), oldType: "int", oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ElectronicTrades_DocumentId",
                table: "ElectronicTrades",
                column: "DocumentId");

            migrationBuilder.CreateIndex(
                name: "IX_ElectronicProducts_CarrierId",
                table: "ElectronicProducts",
                column: "CarrierId");

            migrationBuilder.CreateIndex(
                name: "IX_ElectronicPartners_CompanyId_SharedPartnerId",
                table: "ElectronicPartners",
                columns: new[] { "CompanyId", "SharedPartnerId" },
                unique: true,
                filter: "[SharedPartnerId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ElectronicPartners_SharedPartnerId",
                table: "ElectronicPartners",
                column: "SharedPartnerId");

            migrationBuilder.CreateIndex(
                name: "IX_CommissionAdjustments_AppliedSettlementId",
                table: "CommissionAdjustments",
                column: "AppliedSettlementId");

            migrationBuilder.CreateIndex(
                name: "IX_CommissionAdjustments_CompanyId_RequestKey",
                table: "CommissionAdjustments",
                columns: new[] { "CompanyId", "RequestKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CommissionAdjustments_CustomerId",
                table: "CommissionAdjustments",
                column: "CustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_CommissionAdjustments_SourceSettlementId",
                table: "CommissionAdjustments",
                column: "SourceSettlementId");

            migrationBuilder.CreateIndex(
                name: "IX_CommissionPayments_CompanyId_RequestKey",
                table: "CommissionPayments",
                columns: new[] { "CompanyId", "RequestKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CommissionPayments_FundId",
                table: "CommissionPayments",
                column: "FundId");

            migrationBuilder.CreateIndex(
                name: "IX_CommissionPayments_SettlementId",
                table: "CommissionPayments",
                column: "SettlementId");

            migrationBuilder.CreateIndex(
                name: "IX_CommissionPolicies_CarrierId",
                table: "CommissionPolicies",
                column: "CarrierId");

            migrationBuilder.CreateIndex(
                name: "IX_CommissionPolicies_CompanyId_From_To",
                table: "CommissionPolicies",
                columns: new[] { "CompanyId", "From", "To" });

            migrationBuilder.CreateIndex(
                name: "IX_CommissionPolicies_CustomerId",
                table: "CommissionPolicies",
                column: "CustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_CommissionPolicies_ProductId",
                table: "CommissionPolicies",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_CommissionSettlements_CompanyId_CustomerId_From_To",
                table: "CommissionSettlements",
                columns: new[] { "CompanyId", "CustomerId", "From", "To" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CommissionSettlements_CompanyId_RequestKey",
                table: "CommissionSettlements",
                columns: new[] { "CompanyId", "RequestKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CommissionSettlements_CustomerId",
                table: "CommissionSettlements",
                column: "CustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_ElectronicAllocationReturns_AllocationId",
                table: "ElectronicAllocationReturns",
                column: "AllocationId");

            migrationBuilder.CreateIndex(
                name: "IX_ElectronicAllocationReturns_ReturnId",
                table: "ElectronicAllocationReturns",
                column: "ReturnId");

            migrationBuilder.CreateIndex(
                name: "IX_ElectronicDocumentChanges_CompanyId_DocumentId_At",
                table: "ElectronicDocumentChanges",
                columns: new[] { "CompanyId", "DocumentId", "At" });

            migrationBuilder.CreateIndex(
                name: "IX_ElectronicDocumentChanges_DocumentId",
                table: "ElectronicDocumentChanges",
                column: "DocumentId");

            migrationBuilder.CreateIndex(
                name: "IX_ElectronicDocuments_CompanyId_Number",
                table: "ElectronicDocuments",
                columns: new[] { "CompanyId", "Number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ElectronicDocuments_CompanyId_Outgoing_Date",
                table: "ElectronicDocuments",
                columns: new[] { "CompanyId", "Outgoing", "Date" });

            migrationBuilder.CreateIndex(
                name: "IX_ElectronicDocuments_CompanyId_RequestKey",
                table: "ElectronicDocuments",
                columns: new[] { "CompanyId", "RequestKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ElectronicDocuments_PartnerId",
                table: "ElectronicDocuments",
                column: "PartnerId");

            migrationBuilder.CreateIndex(
                name: "IX_ElectronicReturns_CompanyId_RequestKey",
                table: "ElectronicReturns",
                columns: new[] { "CompanyId", "RequestKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ElectronicReturns_OriginalId",
                table: "ElectronicReturns",
                column: "OriginalId");

            migrationBuilder.AddForeignKey(
                name: "FK_ElectronicPartners_Partners_SharedPartnerId",
                table: "ElectronicPartners",
                column: "SharedPartnerId",
                principalTable: "Partners",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ElectronicProducts_Carriers_CarrierId",
                table: "ElectronicProducts",
                column: "CarrierId",
                principalTable: "Carriers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ElectronicTrades_ElectronicDocuments_DocumentId",
                table: "ElectronicTrades",
                column: "DocumentId",
                principalTable: "ElectronicDocuments",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM [ElectronicDocumentChanges])
                    OR EXISTS (SELECT 1 FROM [CommissionSettlements])
                    OR EXISTS (SELECT 1 FROM [CommissionAdjustments])
                    OR EXISTS (SELECT 1 FROM [CommissionPolicies])
                    OR EXISTS (SELECT 1 FROM [ElectronicReturns])
                    OR EXISTS (SELECT 1 FROM [ElectronicFunds] WHERE [Kind] >= 3)
                    THROW 51010, N'Rollback requires reviewed conversion of new financial documents; historical data was not removed.', 1;
                """);
            migrationBuilder.DropForeignKey(
                name: "FK_ElectronicPartners_Partners_SharedPartnerId",
                table: "ElectronicPartners");

            migrationBuilder.DropForeignKey(
                name: "FK_ElectronicProducts_Carriers_CarrierId",
                table: "ElectronicProducts");

            migrationBuilder.DropForeignKey(
                name: "FK_ElectronicTrades_ElectronicDocuments_DocumentId",
                table: "ElectronicTrades");

            migrationBuilder.DropTable(
                name: "CommissionAdjustments");

            migrationBuilder.DropTable(
                name: "CommissionPayments");

            migrationBuilder.DropTable(
                name: "CommissionPolicies");

            migrationBuilder.DropTable(
                name: "ElectronicAllocationReturns");

            migrationBuilder.DropTable(
                name: "ElectronicDocumentChanges");

            migrationBuilder.DropTable(
                name: "CommissionSettlements");

            migrationBuilder.DropTable(
                name: "ElectronicReturns");

            migrationBuilder.DropTable(
                name: "ElectronicDocuments");

            migrationBuilder.DropIndex(
                name: "IX_ElectronicTrades_DocumentId",
                table: "ElectronicTrades");

            migrationBuilder.DropIndex(
                name: "IX_ElectronicProducts_CarrierId",
                table: "ElectronicProducts");

            migrationBuilder.DropIndex(
                name: "IX_ElectronicPartners_CompanyId_SharedPartnerId",
                table: "ElectronicPartners");

            migrationBuilder.DropIndex(
                name: "IX_ElectronicPartners_SharedPartnerId",
                table: "ElectronicPartners");

            migrationBuilder.DropColumn(
                name: "DocumentId",
                table: "ElectronicTrades");

            migrationBuilder.DropColumn(
                name: "Posted",
                table: "ElectronicTrades");

            migrationBuilder.DropColumn(
                name: "RateOverride",
                table: "ElectronicTrades");

            migrationBuilder.DropColumn(
                name: "Active",
                table: "ElectronicRates");

            migrationBuilder.DropColumn(
                name: "EffectiveTo",
                table: "ElectronicRates");

            migrationBuilder.DropColumn(
                name: "CarrierId",
                table: "ElectronicProducts");

            migrationBuilder.DropColumn(
                name: "AllowDebt",
                table: "ElectronicPartners");

            migrationBuilder.DropColumn(
                name: "SharedPartnerId",
                table: "ElectronicPartners");
        }
    }
}
