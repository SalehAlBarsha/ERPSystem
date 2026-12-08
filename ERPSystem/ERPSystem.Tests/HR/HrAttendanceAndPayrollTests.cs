using ERPSystem.Application.HR.Attendance.Commands;
using ERPSystem.Application.HR.Attendance.Queries;
using ERPSystem.Application.HR.Payroll.Commands;
using ERPSystem.Domain.HR.Entities;
using ERPSystem.Domain.HR.Enums;
using ERPSystem.Infrastructure.Data;
using ERPSystem.Tests.Accounting;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ERPSystem.Tests.HR;

public class HrAttendanceAndPayrollTests
{
    private static ERPDbContext CreateHrContext()
    {
        var ctx = AccountingTestDbHelper.CreateContext();

        var policy = new AttendancePolicy
        {
            Id = 1,
            NameAr = "الدوام الرسمي",
            NameEn = "Standard Shift",
            StartTime1 = new TimeSpan(8, 0, 0),
            EndTime1 = new TimeSpan(16, 0, 0),
            LateGracePeriodMinutes = 15,
            EarlyLeaveGracePeriodMinutes = 10,
            IsActive = true
        };
        ctx.AttendancePolicies.Add(policy);

        ctx.Employees.AddRange(
            new Employee
            {
                Id = 1,
                EmployeeNumber = "EMP-001",
                FirstNameAr = "محمد",
                LastNameAr = "علي",
                HireDate = new DateTime(2025, 1, 1),
                BasicSalary = 3000m,
                AttendancePolicyId = 1,
                IsActive = true
            },
            new Employee
            {
                Id = 2,
                EmployeeNumber = "EMP-002",
                FirstNameAr = "سالم",
                LastNameAr = "عمر",
                HireDate = new DateTime(2025, 1, 1),
                BasicSalary = 2500m,
                AttendancePolicyId = 1,
                IsActive = true
            }
        );

        ctx.SaveChanges();
        return ctx;
    }

    [Fact]
    public async Task SyncBiometricLogs_MultiplePunchesSameDay_ShouldSaveInBatchAndCalculateLate()
    {
        using var ctx = CreateHrContext();
        var handler = new SyncBiometricLogsCommandHandler(ctx);

        var result = await handler.Handle(new SyncBiometricLogsCommand
        {
            Logs = new List<BiometricLogDto>
            {
                new() { EmployeeNumber = "EMP-001", Timestamp = new DateTime(2026, 2, 10, 8, 30, 0), DeviceId = "DEV-1" },
                new() { EmployeeNumber = "EMP-001", Timestamp = new DateTime(2026, 2, 10, 16, 5, 0), DeviceId = "DEV-1" },
                new() { EmployeeNumber = "EMP-002", Timestamp = new DateTime(2026, 2, 10, 8, 5, 0), DeviceId = "DEV-1" }
            }
        }, default);

        result.Should().BeTrue();
        var records = await ctx.AttendanceRecords.OrderBy(r => r.EmployeeId).ToListAsync();
        records.Should().HaveCount(2);

        var emp1Record = records[0];
        emp1Record.Status.Should().Be(AttendanceStatus.Late);
        emp1Record.LateMinutes.Should().Be(30); // 08:30 - 08:00 = 30m (exceeded 15m grace)
        emp1Record.CheckOutTime.Should().Be(new DateTime(2026, 2, 10, 16, 5, 0));

        var emp2Record = records[1];
        emp2Record.Status.Should().Be(AttendanceStatus.Present);
        emp2Record.LateMinutes.Should().BeNull();
    }

    [Fact]
    public async Task GetAttendanceReport_WithEmployeeIdFilter_ShouldReturnOnlySelectedEmployeeRecords()
    {
        using var ctx = CreateHrContext();
        ctx.AttendanceRecords.AddRange(
            new AttendanceRecord { EmployeeId = 1, Date = new DateTime(2026, 2, 10), Status = AttendanceStatus.Present, Notes = "EMP-001" },
            new AttendanceRecord { EmployeeId = 2, Date = new DateTime(2026, 2, 10), Status = AttendanceStatus.Present, Notes = "EMP-002" }
        );
        await ctx.SaveChangesAsync();

        var handler = new GetAttendanceReportQueryHandler(ctx);
        var report = await handler.Handle(new GetAttendanceReportQuery
        {
            Year = 2026,
            Month = 2,
            EmployeeId = 1
        }, default);

        report.Summaries.Should().HaveCount(1);
        report.Summaries[0].EmployeeId.Should().Be(1);
        report.Summaries[0].EmployeeNumber.Should().Be("EMP-001");
        report.IndividualRecords.Should().HaveCount(1);
        report.IndividualRecords[0].Notes.Should().Be("EMP-001");
    }

    [Fact]
    public async Task GeneratePayroll_WhenNoActiveEmployees_ShouldThrowWithoutDeletingExistingDraftPayroll()
    {
        using var ctx = CreateHrContext();
        foreach (var e in ctx.Employees) e.IsActive = false;

        var existingDraft = new Payroll
        {
            FiscalPeriodId = 2,
            PeriodName = "Q1 2026",
            IssueDate = new DateTime(2026, 2, 28),
            Status = PayrollStatus.Draft,
            TotalNetSalary = 1000m
        };
        ctx.Payrolls.Add(existingDraft);
        await ctx.SaveChangesAsync();

        var handler = new GeneratePayrollCommandHandler(ctx);
        var act = async () => await handler.Handle(new GeneratePayrollCommand { FiscalPeriodId = 2, Username = "admin" }, default);

        await act.Should().ThrowAsync<InvalidOperationException>();
        var stillExists = await ctx.Payrolls.AnyAsync(p => p.FiscalPeriodId == 2);
        stillExists.Should().BeTrue();
    }
}
