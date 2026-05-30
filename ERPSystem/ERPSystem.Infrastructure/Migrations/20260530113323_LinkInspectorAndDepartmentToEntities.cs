using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ERPSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class LinkInspectorAndDepartmentToEntities : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "InspectorName",
                table: "ReceiptInspections");

            migrationBuilder.DropColumn(
                name: "Department",
                table: "PurchaseRequests");

            migrationBuilder.AddColumn<int>(
                name: "InspectorEmployeeId",
                table: "ReceiptInspections",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DepartmentId",
                table: "PurchaseRequests",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReceiptInspections_InspectorEmployeeId",
                table: "ReceiptInspections",
                column: "InspectorEmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseRequests_DepartmentId",
                table: "PurchaseRequests",
                column: "DepartmentId");

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseRequests_Departments_DepartmentId",
                table: "PurchaseRequests",
                column: "DepartmentId",
                principalTable: "Departments",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ReceiptInspections_Employees_InspectorEmployeeId",
                table: "ReceiptInspections",
                column: "InspectorEmployeeId",
                principalTable: "Employees",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PurchaseRequests_Departments_DepartmentId",
                table: "PurchaseRequests");

            migrationBuilder.DropForeignKey(
                name: "FK_ReceiptInspections_Employees_InspectorEmployeeId",
                table: "ReceiptInspections");

            migrationBuilder.DropIndex(
                name: "IX_ReceiptInspections_InspectorEmployeeId",
                table: "ReceiptInspections");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseRequests_DepartmentId",
                table: "PurchaseRequests");

            migrationBuilder.DropColumn(
                name: "InspectorEmployeeId",
                table: "ReceiptInspections");

            migrationBuilder.DropColumn(
                name: "DepartmentId",
                table: "PurchaseRequests");

            migrationBuilder.AddColumn<string>(
                name: "InspectorName",
                table: "ReceiptInspections",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Department",
                table: "PurchaseRequests",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);
        }
    }
}
