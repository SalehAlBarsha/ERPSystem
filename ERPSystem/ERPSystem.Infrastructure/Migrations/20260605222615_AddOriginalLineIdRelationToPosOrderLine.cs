using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ERPSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddOriginalLineIdRelationToPosOrderLine : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_PosOrderLines_OriginalLineId",
                table: "PosOrderLines",
                column: "OriginalLineId");

            migrationBuilder.AddForeignKey(
                name: "FK_PosOrderLines_PosOrderLines_OriginalLineId",
                table: "PosOrderLines",
                column: "OriginalLineId",
                principalTable: "PosOrderLines",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PosOrderLines_PosOrderLines_OriginalLineId",
                table: "PosOrderLines");

            migrationBuilder.DropIndex(
                name: "IX_PosOrderLines_OriginalLineId",
                table: "PosOrderLines");
        }
    }
}
