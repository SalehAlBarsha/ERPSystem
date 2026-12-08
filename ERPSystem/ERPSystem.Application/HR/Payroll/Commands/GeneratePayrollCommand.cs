using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.HR.Entities;
using ERPSystem.Domain.HR.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.HR.Payroll.Commands;

public class GeneratePayrollCommand : IRequest<int>
{
    public int FiscalPeriodId { get; set; }
    public string Username { get; set; } = string.Empty;
}

public class GeneratePayrollCommandHandler : IRequestHandler<GeneratePayrollCommand, int>
{
    private readonly IERPDbContext _context;

    public GeneratePayrollCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<int> Handle(GeneratePayrollCommand request, CancellationToken cancellationToken)
    {
        // Fetch fiscal period details
        var period = await _context.FiscalPeriods
            .FirstOrDefaultAsync(p => p.Id == request.FiscalPeriodId, cancellationToken);
        if (period == null)
        {
            throw new InvalidOperationException("الفترة المالية المحددة غير موجودة.");
        }
        if (period.IsClosed)
        {
            throw new InvalidOperationException("الفترة المالية مغلقة بالفعل، لا يمكن توليد رواتب لها.");
        }

        // Fetch active employees with cost centers first so we fail before modifying existing draft payroll
        var employees = await _context.Employees
            .AsNoTracking()
            .Include(e => e.CostCenter)
            .Where(e => e.IsActive)
            .ToListAsync(cancellationToken);

        if (employees.Count == 0)
        {
            throw new InvalidOperationException("لا يوجد موظفون نشطون في النظام لتوليد الرواتب.");
        }

        // Check if payroll already exists for this period
        var existingPayroll = await _context.Payrolls
            .Include(p => p.Lines)
            .FirstOrDefaultAsync(p => p.FiscalPeriodId == request.FiscalPeriodId, cancellationToken);

        if (existingPayroll != null && existingPayroll.Status == PayrollStatus.Approved)
        {
            throw new InvalidOperationException("مسير الرواتب لهذه الفترة معتمد ومرحل بالفعل ولا يمكن توليده مجدداً.");
        }

        var useTx = _context.Database.ProviderName != "Microsoft.EntityFrameworkCore.InMemory" && _context.Database.CurrentTransaction == null;
        await using var tx = useTx ? await _context.Database.BeginTransactionAsync(cancellationToken) : null;

        if (existingPayroll != null)
        {
            // If in Draft, delete the old one to regenerate
            _context.PayrollLines.RemoveRange(existingPayroll.Lines);
            _context.Payrolls.Remove(existingPayroll);
            await _context.SaveChangesAsync(cancellationToken);
        }

        // Fetch HR regulations settings
        decimal absenceRateMultiplier = 1.0m;
        var setting = await _context.SystemSettings
            .FirstOrDefaultAsync(s => s.Key == "HRAbsenceDeductionRate", cancellationToken);
        if (setting != null && decimal.TryParse(setting.Value, out var val))
        {
            absenceRateMultiplier = val;
        }

        var payroll = new Domain.HR.Entities.Payroll
        {
            FiscalPeriodId = request.FiscalPeriodId,
            PeriodName = period.PeriodName,
            IssueDate = DateTime.Now,
            Status = PayrollStatus.Draft,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = request.Username
        };

        decimal totalBasic = 0;
        decimal totalAllowances = 0;
        decimal totalDeductions = 0;
        decimal totalNet = 0;

        var startDate = period.StartDate.Date;
        var endDate = period.EndDate.Date;

        // Fetch all attendance records for this period in one query
        var attendanceRecords = await _context.AttendanceRecords
            .AsNoTracking()
            .Where(r => r.Date >= startDate && r.Date <= endDate)
            .ToListAsync(cancellationToken);

        foreach (var emp in employees)
        {
            // Calculate absences
            var absentDays = attendanceRecords
                .Count(r => r.EmployeeId == emp.Id && r.Status == AttendanceStatus.Absent);

            // Deduct rate: (BasicSalary / 30) * absentDays * multiplier
            decimal dailyBasic = emp.BasicSalary / 30m;
            decimal absenceDeduction = Math.Round(dailyBasic * absentDays * absenceRateMultiplier, 4);

            decimal allowances = emp.HousingAllowance + emp.TransportationAllowance + emp.OtherAllowances;
            decimal netSalary = (emp.BasicSalary + allowances) - absenceDeduction;
            if (netSalary < 0) netSalary = 0;

            // Round values
            absenceDeduction = Math.Round(absenceDeduction, 2);
            netSalary = Math.Round(netSalary, 2);

            var line = new PayrollLine
            {
                EmployeeId = emp.Id,
                BasicSalary = emp.BasicSalary,
                HousingAllowance = emp.HousingAllowance,
                TransportationAllowance = emp.TransportationAllowance,
                OtherAllowances = emp.OtherAllowances,
                AbsenceDeductions = absenceDeduction,
                OtherDeductions = 0, // Manual inputs can be done later
                NetSalary = netSalary,
                Notes = absentDays > 0 ? $"خصم غياب لعدد {absentDays} أيام عمل." : "راتب كامل للشهر."
            };

            payroll.Lines.Add(line);

            totalBasic += emp.BasicSalary;
            totalAllowances += allowances;
            totalDeductions += absenceDeduction;
            totalNet += netSalary;
        }

        payroll.TotalBasicSalary = Math.Round(totalBasic, 2);
        payroll.TotalAllowances = Math.Round(totalAllowances, 2);
        payroll.TotalDeductions = Math.Round(totalDeductions, 2);
        payroll.TotalNetSalary = Math.Round(totalNet, 2);

        _context.Payrolls.Add(payroll);
        await _context.SaveChangesAsync(cancellationToken);
        if (tx != null) await tx.CommitAsync(cancellationToken);

        return payroll.Id;
    }
}
