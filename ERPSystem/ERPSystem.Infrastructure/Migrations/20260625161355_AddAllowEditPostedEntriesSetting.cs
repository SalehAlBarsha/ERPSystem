using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ERPSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddAllowEditPostedEntriesSetting : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CreatedByIp",
                table: "AccountingSettings");

            migrationBuilder.DropColumn(
                name: "UpdatedByIp",
                table: "AccountingSettings");

            migrationBuilder.AddColumn<bool>(
                name: "AllowEditPostedEntries",
                table: "AccountingSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AllowEditPostedEntries",
                table: "AccountingSettings");

            migrationBuilder.AddColumn<string>(
                name: "CreatedByIp",
                table: "AccountingSettings",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "UpdatedByIp",
                table: "AccountingSettings",
                type: "nvarchar(max)",
                nullable: true);
        }
    }
}
