using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ERPSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddBranchDefaultWarehouse : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "DefaultWarehouseId",
                table: "Branches",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Branches_DefaultWarehouseId",
                table: "Branches",
                column: "DefaultWarehouseId");

            migrationBuilder.AddForeignKey(
                name: "FK_Branches_Warehouses_DefaultWarehouseId",
                table: "Branches",
                column: "DefaultWarehouseId",
                principalTable: "Warehouses",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Branches_Warehouses_DefaultWarehouseId",
                table: "Branches");

            migrationBuilder.DropIndex(
                name: "IX_Branches_DefaultWarehouseId",
                table: "Branches");

            migrationBuilder.DropColumn(
                name: "DefaultWarehouseId",
                table: "Branches");
        }
    }
}
