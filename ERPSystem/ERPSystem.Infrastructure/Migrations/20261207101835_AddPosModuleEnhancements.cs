using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ERPSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddPosModuleEnhancements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "WarehouseId",
                table: "PosOrders",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "EnableTax",
                table: "PosConfigs",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "PosPinHash",
                table: "AppUsers",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_PosOrders_WarehouseId",
                table: "PosOrders",
                column: "WarehouseId");

            migrationBuilder.AddForeignKey(
                name: "FK_PosOrders_Warehouses_WarehouseId",
                table: "PosOrders",
                column: "WarehouseId",
                principalTable: "Warehouses",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PosOrders_Warehouses_WarehouseId",
                table: "PosOrders");

            migrationBuilder.DropIndex(
                name: "IX_PosOrders_WarehouseId",
                table: "PosOrders");

            migrationBuilder.DropColumn(
                name: "WarehouseId",
                table: "PosOrders");

            migrationBuilder.DropColumn(
                name: "EnableTax",
                table: "PosConfigs");

            migrationBuilder.DropColumn(
                name: "PosPinHash",
                table: "AppUsers");
        }
    }
}
