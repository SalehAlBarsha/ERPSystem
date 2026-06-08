using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ERPSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddBranchesIntegration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<int>(
                name: "RevenueAccountId",
                table: "PosConfigs",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AlterColumn<int>(
                name: "InventoryAccountId",
                table: "PosConfigs",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AlterColumn<int>(
                name: "CostOfGoodsAccountId",
                table: "PosConfigs",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddColumn<int>(
                name: "BranchId",
                table: "PosConfigs",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Branches",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    NameAr = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    NameEn = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CostCenterId = table.Column<int>(type: "int", nullable: true),
                    RevenueAccountId = table.Column<int>(type: "int", nullable: false),
                    CostOfGoodsAccountId = table.Column<int>(type: "int", nullable: false),
                    InventoryAccountId = table.Column<int>(type: "int", nullable: false),
                    TaxAccountId = table.Column<int>(type: "int", nullable: true),
                    DiscountAccountId = table.Column<int>(type: "int", nullable: true),
                    CustomerReceivableAccountId = table.Column<int>(type: "int", nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Branches", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Branches_Accounts_CostOfGoodsAccountId",
                        column: x => x.CostOfGoodsAccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Branches_Accounts_CustomerReceivableAccountId",
                        column: x => x.CustomerReceivableAccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Branches_Accounts_DiscountAccountId",
                        column: x => x.DiscountAccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Branches_Accounts_InventoryAccountId",
                        column: x => x.InventoryAccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Branches_Accounts_RevenueAccountId",
                        column: x => x.RevenueAccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Branches_Accounts_TaxAccountId",
                        column: x => x.TaxAccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Branches_CostCenters_CostCenterId",
                        column: x => x.CostCenterId,
                        principalTable: "CostCenters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PosConfigs_BranchId",
                table: "PosConfigs",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_Branches_Code",
                table: "Branches",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Branches_CostCenterId",
                table: "Branches",
                column: "CostCenterId");

            migrationBuilder.CreateIndex(
                name: "IX_Branches_CostOfGoodsAccountId",
                table: "Branches",
                column: "CostOfGoodsAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_Branches_CustomerReceivableAccountId",
                table: "Branches",
                column: "CustomerReceivableAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_Branches_DiscountAccountId",
                table: "Branches",
                column: "DiscountAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_Branches_InventoryAccountId",
                table: "Branches",
                column: "InventoryAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_Branches_RevenueAccountId",
                table: "Branches",
                column: "RevenueAccountId");

            migrationBuilder.CreateIndex(
                name: "IX_Branches_TaxAccountId",
                table: "Branches",
                column: "TaxAccountId");

            migrationBuilder.AddForeignKey(
                name: "FK_PosConfigs_Branches_BranchId",
                table: "PosConfigs",
                column: "BranchId",
                principalTable: "Branches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PosConfigs_Branches_BranchId",
                table: "PosConfigs");

            migrationBuilder.DropTable(
                name: "Branches");

            migrationBuilder.DropIndex(
                name: "IX_PosConfigs_BranchId",
                table: "PosConfigs");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "PosConfigs");

            migrationBuilder.AlterColumn<int>(
                name: "RevenueAccountId",
                table: "PosConfigs",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "InventoryAccountId",
                table: "PosConfigs",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "CostOfGoodsAccountId",
                table: "PosConfigs",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);
        }
    }
}
