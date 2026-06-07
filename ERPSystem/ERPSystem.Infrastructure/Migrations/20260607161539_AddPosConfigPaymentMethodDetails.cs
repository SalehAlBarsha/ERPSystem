using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ERPSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddPosConfigPaymentMethodDetails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "BankId",
                table: "PosConfigPaymentMethods",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "RequiresReference",
                table: "PosConfigPaymentMethods",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "IX_PosConfigPaymentMethods_BankId",
                table: "PosConfigPaymentMethods",
                column: "BankId");

            migrationBuilder.AddForeignKey(
                name: "FK_PosConfigPaymentMethods_Banks_BankId",
                table: "PosConfigPaymentMethods",
                column: "BankId",
                principalTable: "Banks",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PosConfigPaymentMethods_Banks_BankId",
                table: "PosConfigPaymentMethods");

            migrationBuilder.DropIndex(
                name: "IX_PosConfigPaymentMethods_BankId",
                table: "PosConfigPaymentMethods");

            migrationBuilder.DropColumn(
                name: "BankId",
                table: "PosConfigPaymentMethods");

            migrationBuilder.DropColumn(
                name: "RequiresReference",
                table: "PosConfigPaymentMethods");
        }
    }
}
