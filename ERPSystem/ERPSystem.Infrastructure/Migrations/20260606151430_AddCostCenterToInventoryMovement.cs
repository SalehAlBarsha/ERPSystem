using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ERPSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddCostCenterToInventoryMovement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CostCenterId",
                table: "InventoryMovements",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_InventoryMovements_CostCenterId",
                table: "InventoryMovements",
                column: "CostCenterId");

            migrationBuilder.AddForeignKey(
                name: "FK_InventoryMovements_CostCenters_CostCenterId",
                table: "InventoryMovements",
                column: "CostCenterId",
                principalTable: "CostCenters",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_InventoryMovements_CostCenters_CostCenterId",
                table: "InventoryMovements");

            migrationBuilder.DropIndex(
                name: "IX_InventoryMovements_CostCenterId",
                table: "InventoryMovements");

            migrationBuilder.DropColumn(
                name: "CostCenterId",
                table: "InventoryMovements");
        }
    }
}
