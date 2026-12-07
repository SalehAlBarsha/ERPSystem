using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ERPSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddAccountingEnhancements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CheckBounceReason",
                table: "Vouchers",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CheckClearedDate",
                table: "Vouchers",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CheckClearingJournalEntryId",
                table: "Vouchers",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CheckStatus",
                table: "Vouchers",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.Sql(@"
IF COL_LENGTH(N'Items', N'CostingMethod') IS NULL
    ALTER TABLE [Items] ADD [CostingMethod] int NOT NULL DEFAULT 0;
IF COL_LENGTH(N'Items', N'MinStock') IS NULL
    ALTER TABLE [Items] ADD [MinStock] decimal(18,4) NOT NULL DEFAULT 0;
IF COL_LENGTH(N'InventoryMovementLines', N'IsShortage') IS NULL
    ALTER TABLE [InventoryMovementLines] ADD [IsShortage] bit NOT NULL DEFAULT CAST(0 AS bit);");

            migrationBuilder.AddColumn<DateTime>(
                name: "ClosedAt",
                table: "FiscalYears",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ClosedBy",
                table: "FiscalYears",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ClosingJournalEntryId",
                table: "FiscalYears",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "OpeningJournalEntryId",
                table: "FiscalYears",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ChecksUnderCollectionAccountId",
                table: "AccountingSettings",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "NotesPayableAccountId",
                table: "AccountingSettings",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "OpeningBalanceMode",
                table: "AccountingSettings",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "PartyBalanceSource",
                table: "AccountingSettings",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "RetainedEarningsAccountId",
                table: "AccountingSettings",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "UseCheckLifecycle",
                table: "AccountingSettings",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.CreateTable(
                name: "FiscalYearOpeningBalances",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FiscalYearId = table.Column<int>(type: "int", nullable: false),
                    AccountId = table.Column<int>(type: "int", nullable: false),
                    DebitBalance = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    CreditBalance = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    CostCenterId = table.Column<int>(type: "int", nullable: true),
                    CustomerId = table.Column<int>(type: "int", nullable: true),
                    VendorId = table.Column<int>(type: "int", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FiscalYearOpeningBalances", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FiscalYearOpeningBalances_Accounts_AccountId",
                        column: x => x.AccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FiscalYearOpeningBalances_CostCenters_CostCenterId",
                        column: x => x.CostCenterId,
                        principalTable: "CostCenters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FiscalYearOpeningBalances_Customers_CustomerId",
                        column: x => x.CustomerId,
                        principalTable: "Customers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FiscalYearOpeningBalances_FiscalYears_FiscalYearId",
                        column: x => x.FiscalYearId,
                        principalTable: "FiscalYears",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_FiscalYearOpeningBalances_Vendors_VendorId",
                        column: x => x.VendorId,
                        principalTable: "Vendors",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.Sql(@"
IF OBJECT_ID(N'[PhysicalCounts]', N'U') IS NULL
BEGIN
    CREATE TABLE [PhysicalCounts] (
        [Id] int NOT NULL IDENTITY(1,1),
        [CountNumber] nvarchar(50) NOT NULL,
        [WarehouseId] int NOT NULL,
        [CountDate] datetime2 NOT NULL,
        [Status] int NOT NULL,
        [Description] nvarchar(500) NULL,
        [Notes] nvarchar(1000) NULL,
        [ApprovedAt] datetime2 NULL,
        [ApprovedBy] nvarchar(100) NULL,
        [AdjustmentMovementId] int NULL,
        [CreatedBy] nvarchar(100) NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedBy] nvarchar(100) NULL,
        [UpdatedAt] datetime2 NULL,
        CONSTRAINT [PK_PhysicalCounts] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_PhysicalCounts_InventoryMovements_AdjustmentMovementId] FOREIGN KEY ([AdjustmentMovementId]) REFERENCES [InventoryMovements] ([Id]) ON DELETE SET NULL,
        CONSTRAINT [FK_PhysicalCounts_Warehouses_WarehouseId] FOREIGN KEY ([WarehouseId]) REFERENCES [Warehouses] ([Id]) ON DELETE NO ACTION
    );
    CREATE INDEX [IX_PhysicalCounts_AdjustmentMovementId] ON [PhysicalCounts] ([AdjustmentMovementId]);
    CREATE UNIQUE INDEX [IX_PhysicalCounts_CountNumber] ON [PhysicalCounts] ([CountNumber]);
    CREATE INDEX [IX_PhysicalCounts_WarehouseId] ON [PhysicalCounts] ([WarehouseId]);
END");

            migrationBuilder.CreateTable(
                name: "VendorLedgers",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    VendorId = table.Column<int>(type: "int", nullable: false),
                    TransactionDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    TransactionType = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ReferenceNumber = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ReferenceId = table.Column<int>(type: "int", nullable: true),
                    Debit = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    Credit = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    RunningBalance = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VendorLedgers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_VendorLedgers_Vendors_VendorId",
                        column: x => x.VendorId,
                        principalTable: "Vendors",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.Sql(@"
IF OBJECT_ID(N'[PhysicalCountLines]', N'U') IS NULL
BEGIN
    CREATE TABLE [PhysicalCountLines] (
        [Id] int NOT NULL IDENTITY(1,1),
        [PhysicalCountId] int NOT NULL,
        [ItemId] int NOT NULL,
        [SystemQuantity] decimal(18,4) NOT NULL,
        [CountedQuantity] decimal(18,4) NOT NULL,
        [UnitCost] decimal(18,4) NOT NULL,
        [Notes] nvarchar(500) NULL,
        [ItemBatchId] int NULL,
        CONSTRAINT [PK_PhysicalCountLines] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_PhysicalCountLines_ItemBatches_ItemBatchId] FOREIGN KEY ([ItemBatchId]) REFERENCES [ItemBatches] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_PhysicalCountLines_Items_ItemId] FOREIGN KEY ([ItemId]) REFERENCES [Items] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_PhysicalCountLines_PhysicalCounts_PhysicalCountId] FOREIGN KEY ([PhysicalCountId]) REFERENCES [PhysicalCounts] ([Id]) ON DELETE CASCADE
    );
    CREATE INDEX [IX_PhysicalCountLines_ItemBatchId] ON [PhysicalCountLines] ([ItemBatchId]);
    CREATE INDEX [IX_PhysicalCountLines_ItemId] ON [PhysicalCountLines] ([ItemId]);
    CREATE INDEX [IX_PhysicalCountLines_PhysicalCountId] ON [PhysicalCountLines] ([PhysicalCountId]);
END");

            migrationBuilder.CreateIndex(
                name: "IX_Vouchers_CheckClearingJournalEntryId",
                table: "Vouchers",
                column: "CheckClearingJournalEntryId");

            migrationBuilder.CreateIndex(
                name: "IX_FiscalYears_ClosingJournalEntryId",
                table: "FiscalYears",
                column: "ClosingJournalEntryId");

            migrationBuilder.CreateIndex(
                name: "IX_FiscalYears_OpeningJournalEntryId",
                table: "FiscalYears",
                column: "OpeningJournalEntryId");

            migrationBuilder.CreateIndex(
                name: "IX_FiscalYearOpeningBalances_AccountId",
                table: "FiscalYearOpeningBalances",
                column: "AccountId");

            migrationBuilder.CreateIndex(
                name: "IX_FiscalYearOpeningBalances_CostCenterId",
                table: "FiscalYearOpeningBalances",
                column: "CostCenterId");

            migrationBuilder.CreateIndex(
                name: "IX_FiscalYearOpeningBalances_CustomerId",
                table: "FiscalYearOpeningBalances",
                column: "CustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_FiscalYearOpeningBalances_FiscalYearId",
                table: "FiscalYearOpeningBalances",
                column: "FiscalYearId");

            migrationBuilder.CreateIndex(
                name: "IX_FiscalYearOpeningBalances_VendorId",
                table: "FiscalYearOpeningBalances",
                column: "VendorId");

            // PhysicalCountLines / PhysicalCounts indexes are created inside the conditional blocks above.

            migrationBuilder.CreateIndex(
                name: "IX_VendorLedgers_VendorId",
                table: "VendorLedgers",
                column: "VendorId");

            migrationBuilder.AddForeignKey(
                name: "FK_FiscalYears_JournalEntries_ClosingJournalEntryId",
                table: "FiscalYears",
                column: "ClosingJournalEntryId",
                principalTable: "JournalEntries",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_FiscalYears_JournalEntries_OpeningJournalEntryId",
                table: "FiscalYears",
                column: "OpeningJournalEntryId",
                principalTable: "JournalEntries",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Vouchers_JournalEntries_CheckClearingJournalEntryId",
                table: "Vouchers",
                column: "CheckClearingJournalEntryId",
                principalTable: "JournalEntries",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_FiscalYears_JournalEntries_ClosingJournalEntryId",
                table: "FiscalYears");

            migrationBuilder.DropForeignKey(
                name: "FK_FiscalYears_JournalEntries_OpeningJournalEntryId",
                table: "FiscalYears");

            migrationBuilder.DropForeignKey(
                name: "FK_Vouchers_JournalEntries_CheckClearingJournalEntryId",
                table: "Vouchers");

            migrationBuilder.DropTable(
                name: "FiscalYearOpeningBalances");

            migrationBuilder.DropTable(
                name: "PhysicalCountLines");

            migrationBuilder.DropTable(
                name: "VendorLedgers");

            migrationBuilder.DropTable(
                name: "PhysicalCounts");

            migrationBuilder.DropIndex(
                name: "IX_Vouchers_CheckClearingJournalEntryId",
                table: "Vouchers");

            migrationBuilder.DropIndex(
                name: "IX_FiscalYears_ClosingJournalEntryId",
                table: "FiscalYears");

            migrationBuilder.DropIndex(
                name: "IX_FiscalYears_OpeningJournalEntryId",
                table: "FiscalYears");

            migrationBuilder.DropColumn(
                name: "CheckBounceReason",
                table: "Vouchers");

            migrationBuilder.DropColumn(
                name: "CheckClearedDate",
                table: "Vouchers");

            migrationBuilder.DropColumn(
                name: "CheckClearingJournalEntryId",
                table: "Vouchers");

            migrationBuilder.DropColumn(
                name: "CheckStatus",
                table: "Vouchers");

            migrationBuilder.DropColumn(
                name: "CostingMethod",
                table: "Items");

            migrationBuilder.DropColumn(
                name: "MinStock",
                table: "Items");

            migrationBuilder.DropColumn(
                name: "IsShortage",
                table: "InventoryMovementLines");

            migrationBuilder.DropColumn(
                name: "ClosedAt",
                table: "FiscalYears");

            migrationBuilder.DropColumn(
                name: "ClosedBy",
                table: "FiscalYears");

            migrationBuilder.DropColumn(
                name: "ClosingJournalEntryId",
                table: "FiscalYears");

            migrationBuilder.DropColumn(
                name: "OpeningJournalEntryId",
                table: "FiscalYears");

            migrationBuilder.DropColumn(
                name: "ChecksUnderCollectionAccountId",
                table: "AccountingSettings");

            migrationBuilder.DropColumn(
                name: "NotesPayableAccountId",
                table: "AccountingSettings");

            migrationBuilder.DropColumn(
                name: "OpeningBalanceMode",
                table: "AccountingSettings");

            migrationBuilder.DropColumn(
                name: "PartyBalanceSource",
                table: "AccountingSettings");

            migrationBuilder.DropColumn(
                name: "RetainedEarningsAccountId",
                table: "AccountingSettings");

            migrationBuilder.DropColumn(
                name: "UseCheckLifecycle",
                table: "AccountingSettings");
        }
    }
}
