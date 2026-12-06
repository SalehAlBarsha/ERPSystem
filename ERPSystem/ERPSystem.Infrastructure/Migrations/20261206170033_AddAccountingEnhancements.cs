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

            migrationBuilder.AddColumn<int>(
                name: "CostingMethod",
                table: "Items",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "MinStock",
                table: "Items",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<bool>(
                name: "IsShortage",
                table: "InventoryMovementLines",
                type: "bit",
                nullable: false,
                defaultValue: false);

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

            migrationBuilder.CreateTable(
                name: "PhysicalCounts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CountNumber = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    WarehouseId = table.Column<int>(type: "int", nullable: false),
                    CountDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ApprovedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ApprovedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    AdjustmentMovementId = table.Column<int>(type: "int", nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PhysicalCounts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PhysicalCounts_InventoryMovements_AdjustmentMovementId",
                        column: x => x.AdjustmentMovementId,
                        principalTable: "InventoryMovements",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_PhysicalCounts_Warehouses_WarehouseId",
                        column: x => x.WarehouseId,
                        principalTable: "Warehouses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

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

            migrationBuilder.CreateTable(
                name: "PhysicalCountLines",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PhysicalCountId = table.Column<int>(type: "int", nullable: false),
                    ItemId = table.Column<int>(type: "int", nullable: false),
                    SystemQuantity = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    CountedQuantity = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    UnitCost = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ItemBatchId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PhysicalCountLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PhysicalCountLines_ItemBatches_ItemBatchId",
                        column: x => x.ItemBatchId,
                        principalTable: "ItemBatches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PhysicalCountLines_Items_ItemId",
                        column: x => x.ItemId,
                        principalTable: "Items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PhysicalCountLines_PhysicalCounts_PhysicalCountId",
                        column: x => x.PhysicalCountId,
                        principalTable: "PhysicalCounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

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

            migrationBuilder.CreateIndex(
                name: "IX_PhysicalCountLines_ItemBatchId",
                table: "PhysicalCountLines",
                column: "ItemBatchId");

            migrationBuilder.CreateIndex(
                name: "IX_PhysicalCountLines_ItemId",
                table: "PhysicalCountLines",
                column: "ItemId");

            migrationBuilder.CreateIndex(
                name: "IX_PhysicalCountLines_PhysicalCountId",
                table: "PhysicalCountLines",
                column: "PhysicalCountId");

            migrationBuilder.CreateIndex(
                name: "IX_PhysicalCounts_AdjustmentMovementId",
                table: "PhysicalCounts",
                column: "AdjustmentMovementId");

            migrationBuilder.CreateIndex(
                name: "IX_PhysicalCounts_CountNumber",
                table: "PhysicalCounts",
                column: "CountNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PhysicalCounts_WarehouseId",
                table: "PhysicalCounts",
                column: "WarehouseId");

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
