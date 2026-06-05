using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ERPSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddSessionIdToPosPayment : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "SessionId",
                table: "PosPayments",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_PosPayments_SessionId",
                table: "PosPayments",
                column: "SessionId");

            migrationBuilder.AddForeignKey(
                name: "FK_PosPayments_PosSessions_SessionId",
                table: "PosPayments",
                column: "SessionId",
                principalTable: "PosSessions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PosPayments_PosSessions_SessionId",
                table: "PosPayments");

            migrationBuilder.DropIndex(
                name: "IX_PosPayments_SessionId",
                table: "PosPayments");

            migrationBuilder.DropColumn(
                name: "SessionId",
                table: "PosPayments");
        }
    }
}
