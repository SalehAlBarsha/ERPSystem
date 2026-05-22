using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ERPSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddAttendancePolicies : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "AttendancePolicyId",
                table: "Employees",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "EarlyLeaveMinutes",
                table: "AttendanceRecords",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "LateMinutes",
                table: "AttendanceRecords",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AttendancePolicies",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    NameAr = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    NameEn = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    StartTime1 = table.Column<TimeSpan>(type: "time", nullable: false),
                    EndTime1 = table.Column<TimeSpan>(type: "time", nullable: false),
                    StartTime2 = table.Column<TimeSpan>(type: "time", nullable: true),
                    EndTime2 = table.Column<TimeSpan>(type: "time", nullable: true),
                    LateGracePeriodMinutes = table.Column<int>(type: "int", nullable: false),
                    EarlyLeaveGracePeriodMinutes = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AttendancePolicies", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Employees_AttendancePolicyId",
                table: "Employees",
                column: "AttendancePolicyId");

            migrationBuilder.AddForeignKey(
                name: "FK_Employees_AttendancePolicies_AttendancePolicyId",
                table: "Employees",
                column: "AttendancePolicyId",
                principalTable: "AttendancePolicies",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Employees_AttendancePolicies_AttendancePolicyId",
                table: "Employees");

            migrationBuilder.DropTable(
                name: "AttendancePolicies");

            migrationBuilder.DropIndex(
                name: "IX_Employees_AttendancePolicyId",
                table: "Employees");

            migrationBuilder.DropColumn(
                name: "AttendancePolicyId",
                table: "Employees");

            migrationBuilder.DropColumn(
                name: "EarlyLeaveMinutes",
                table: "AttendanceRecords");

            migrationBuilder.DropColumn(
                name: "LateMinutes",
                table: "AttendanceRecords");
        }
    }
}
