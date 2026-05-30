using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ERPSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class LinkEmployeeToGoodsReceipt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ReceivedBy",
                table: "GoodsReceipts");

            migrationBuilder.AddColumn<int>(
                name: "ReceivedByEmployeeId",
                table: "GoodsReceipts",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_GoodsReceipts_ReceivedByEmployeeId",
                table: "GoodsReceipts",
                column: "ReceivedByEmployeeId");

            migrationBuilder.AddForeignKey(
                name: "FK_GoodsReceipts_Employees_ReceivedByEmployeeId",
                table: "GoodsReceipts",
                column: "ReceivedByEmployeeId",
                principalTable: "Employees",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_GoodsReceipts_Employees_ReceivedByEmployeeId",
                table: "GoodsReceipts");

            migrationBuilder.DropIndex(
                name: "IX_GoodsReceipts_ReceivedByEmployeeId",
                table: "GoodsReceipts");

            migrationBuilder.DropColumn(
                name: "ReceivedByEmployeeId",
                table: "GoodsReceipts");

            migrationBuilder.AddColumn<string>(
                name: "ReceivedBy",
                table: "GoodsReceipts",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);
        }
    }
}
