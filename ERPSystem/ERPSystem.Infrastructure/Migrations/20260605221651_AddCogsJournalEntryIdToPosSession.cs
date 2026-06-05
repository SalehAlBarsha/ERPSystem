using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ERPSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddCogsJournalEntryIdToPosSession : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CogsJournalEntryId",
                table: "PosSessions",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_PosSessions_CogsJournalEntryId",
                table: "PosSessions",
                column: "CogsJournalEntryId");

            migrationBuilder.AddForeignKey(
                name: "FK_PosSessions_JournalEntries_CogsJournalEntryId",
                table: "PosSessions",
                column: "CogsJournalEntryId",
                principalTable: "JournalEntries",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PosSessions_JournalEntries_CogsJournalEntryId",
                table: "PosSessions");

            migrationBuilder.DropIndex(
                name: "IX_PosSessions_CogsJournalEntryId",
                table: "PosSessions");

            migrationBuilder.DropColumn(
                name: "CogsJournalEntryId",
                table: "PosSessions");
        }
    }
}
