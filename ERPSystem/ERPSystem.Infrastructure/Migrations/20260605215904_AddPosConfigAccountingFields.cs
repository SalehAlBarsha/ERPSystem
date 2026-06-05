using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ERPSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddPosConfigAccountingFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CostCenterId",
                table: "PosConfigs",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DefaultCustomerId",
                table: "PosConfigs",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SafeId",
                table: "PosConfigs",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_PosConfigs_CostCenterId",
                table: "PosConfigs",
                column: "CostCenterId");

            migrationBuilder.CreateIndex(
                name: "IX_PosConfigs_DefaultCustomerId",
                table: "PosConfigs",
                column: "DefaultCustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_PosConfigs_SafeId",
                table: "PosConfigs",
                column: "SafeId");

            migrationBuilder.AddForeignKey(
                name: "FK_PosConfigs_CostCenters_CostCenterId",
                table: "PosConfigs",
                column: "CostCenterId",
                principalTable: "CostCenters",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PosConfigs_Customers_DefaultCustomerId",
                table: "PosConfigs",
                column: "DefaultCustomerId",
                principalTable: "Customers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PosConfigs_Safes_SafeId",
                table: "PosConfigs",
                column: "SafeId",
                principalTable: "Safes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PosConfigs_CostCenters_CostCenterId",
                table: "PosConfigs");

            migrationBuilder.DropForeignKey(
                name: "FK_PosConfigs_Customers_DefaultCustomerId",
                table: "PosConfigs");

            migrationBuilder.DropForeignKey(
                name: "FK_PosConfigs_Safes_SafeId",
                table: "PosConfigs");

            migrationBuilder.DropIndex(
                name: "IX_PosConfigs_CostCenterId",
                table: "PosConfigs");

            migrationBuilder.DropIndex(
                name: "IX_PosConfigs_DefaultCustomerId",
                table: "PosConfigs");

            migrationBuilder.DropIndex(
                name: "IX_PosConfigs_SafeId",
                table: "PosConfigs");

            migrationBuilder.DropColumn(
                name: "CostCenterId",
                table: "PosConfigs");

            migrationBuilder.DropColumn(
                name: "DefaultCustomerId",
                table: "PosConfigs");

            migrationBuilder.DropColumn(
                name: "SafeId",
                table: "PosConfigs");
        }
    }
}
