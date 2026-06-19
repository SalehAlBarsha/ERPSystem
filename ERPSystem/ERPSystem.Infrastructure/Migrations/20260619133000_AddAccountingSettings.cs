using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ERPSystem.Infrastructure.Migrations;

/// <inheritdoc />
public partial class AddAccountingSettings : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "AccountingSettings",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                IncomeStatementRevenueAccounts = table.Column<string>(type: "nvarchar(max)", nullable: false),
                IncomeStatementCOGSAccounts = table.Column<string>(type: "nvarchar(max)", nullable: false),
                IncomeStatementAdminExpensesAccounts = table.Column<string>(type: "nvarchar(max)", nullable: false),
                IncomeStatementSellingExpensesAccounts = table.Column<string>(type: "nvarchar(max)", nullable: false),
                IncomeStatementOtherRevenuesAccounts = table.Column<string>(type: "nvarchar(max)", nullable: false),
                IncomeStatementOtherExpensesAccounts = table.Column<string>(type: "nvarchar(max)", nullable: false),
                RevenueExpenseRevenueAccounts = table.Column<string>(type: "nvarchar(max)", nullable: false),
                RevenueExpenseExpenseAccounts = table.Column<string>(type: "nvarchar(max)", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreatedByIp = table.Column<string>(type: "nvarchar(max)", nullable: true),
                UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                UpdatedByIp = table.Column<string>(type: "nvarchar(max)", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AccountingSettings", x => x.Id);
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "AccountingSettings");
    }
}
