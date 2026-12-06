using ERPSystem.Application.Accounting.Services;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using ERPSystem.Domain.HR.Entities;
using ERPSystem.Domain.HR.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.HR.Payroll.Commands;

public class ApprovePayrollCommand : IRequest<bool>
{
    public int PayrollId { get; set; }
    public string Username { get; set; } = string.Empty;
}

public class ApprovePayrollCommandHandler : IRequestHandler<ApprovePayrollCommand, bool>
{
    private readonly IERPDbContext _context;

    public ApprovePayrollCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(ApprovePayrollCommand request, CancellationToken cancellationToken)
    {
        var payroll = await _context.Payrolls
            .Include(p => p.Lines)
                .ThenInclude(l => l.Employee)
                    .ThenInclude(e => e.CostCenter)
            .FirstOrDefaultAsync(p => p.Id == request.PayrollId, cancellationToken);

        if (payroll == null)
        {
            throw new InvalidOperationException("مسير الرواتب المحدّد غير موجود.");
        }

        if (payroll.Status == PayrollStatus.Approved)
        {
            throw new InvalidOperationException("مسير الرواتب معتمد بالفعل مسبقاً.");
        }

        if (payroll.Lines.Count == 0)
        {
            throw new InvalidOperationException("لا توجد تفاصيل رواتب في هذا المسير لاعتماده.");
        }

        // Fetch Accounting settings from system settings
        var expenseSetting = await _context.SystemSettings
            .FirstOrDefaultAsync(s => s.Key == "PayrollExpenseAccountId", cancellationToken);
        var payableSetting = await _context.SystemSettings
            .FirstOrDefaultAsync(s => s.Key == "PayrollPayableAccountId", cancellationToken);

        if (expenseSetting == null || payableSetting == null || 
            string.IsNullOrEmpty(expenseSetting.Value) || string.IsNullOrEmpty(payableSetting.Value))
        {
            throw new InvalidOperationException("يرجى ربط حسابات الرواتب والأجور أولاً من شاشة إعدادات الموارد البشرية.");
        }

        if (!int.TryParse(expenseSetting.Value, out int expenseAccountId) || 
            !int.TryParse(payableSetting.Value, out int payableAccountId))
        {
            throw new InvalidOperationException("الحسابات المرتبطة بالرواتب غير صالحة. يرجى إعادة ربطها في إعدادات الموارد البشرية.");
        }

        // Validate that accounts exist and are not summary accounts
        var accounts = await _context.Accounts
            .Where(a => a.Id == expenseAccountId || a.Id == payableAccountId)
            .ToListAsync(cancellationToken);

        var expAccount = accounts.FirstOrDefault(a => a.Id == expenseAccountId);
        var payAccount = accounts.FirstOrDefault(a => a.Id == payableAccountId);

        if (expAccount == null || payAccount == null)
        {
            throw new InvalidOperationException("أحد الحسابات المرتبطة بالرواتب لم يعد موجوداً في الدليل.");
        }
        if (expAccount.IsSummary || payAccount.IsSummary)
        {
            throw new InvalidOperationException("لا يمكن ترحيل الرواتب إلى حساب تجميعي. يرجى تحديد حسابات فرعية من شاشة الإعدادات.");
        }
        if (!expAccount.IsActive || !payAccount.IsActive)
        {
            throw new InvalidOperationException("الحسابات المرتبطة بالرواتب غير نشطة.");
        }

        var payrollPeriod = await _context.FiscalPeriods
            .Include(p => p.FiscalYear)
            .FirstOrDefaultAsync(p => p.Id == payroll.FiscalPeriodId, cancellationToken)
            ?? throw new InvalidOperationException("الفترة المالية لمسير الرواتب غير موجودة.");
        if (payrollPeriod.IsClosed || payrollPeriod.FiscalYear.IsClosed)
        {
            throw new InvalidOperationException("الفترة المالية أو السنة المالية لمسير الرواتب مغلقة. لا يمكن اعتماد وترحيل المسير.");
        }

        // Get Base Currency
        var baseCurr = await _context.Currencies
            .FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken);
        if (baseCurr == null)
        {
            throw new InvalidOperationException("لم يتم تحديد عملة أساسية للنظام. يرجى تكوين العملات أولاً.");
        }

        var jeNumber = await AccountingTreeHelper.GetNextJournalEntryNumberAsync(_context, cancellationToken);

        var entry = new JournalEntry
        {
            EntryNumber = jeNumber,
            EntryDate = DateTime.Today,
            Description = $"قيد استحقاق رواتب الموظفين لشهر: {payroll.PeriodName}",
            Reference = $"PR-{payroll.Id}",
            Status = JournalEntryStatus.Posted, // Posted automatically
            PostedAt = DateTime.UtcNow,
            PostedBy = request.Username,
            FiscalPeriodId = payroll.FiscalPeriodId,
            CurrencyId = baseCurr.Id,
            ExchangeRate = baseCurr.ExchangeRate,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = request.Username
        };

        // Group payroll lines by Employee's Cost Center
        var groupedLines = payroll.Lines
            .GroupBy(l => l.Employee.CostCenterId)
            .ToList();

        int lineOrder = 1;

        // Debit side (Salaries Expense split by Cost Center)
        foreach (var grp in groupedLines)
        {
            var netSum = grp.Sum(l => l.NetSalary);
            if (netSum <= 0) continue;

            var costCenterName = grp.Key.HasValue 
                ? (grp.First().Employee.CostCenter?.NameAr ?? grp.First().Employee.CostCenter?.NameEn ?? "غير محدد")
                : "عام";

            entry.Lines.Add(new JournalEntryLine
            {
                AccountId = expenseAccountId,
                DebitAmount = netSum,
                CreditAmount = 0,
                BaseDebitAmount = Math.Round(netSum * baseCurr.ExchangeRate, 4),
                BaseCreditAmount = 0,
                Description = $"مصروف الرواتب والأجور - مركز تكلفة: {costCenterName} - شهر {payroll.PeriodName}",
                CostCenterId = grp.Key,
                LineOrder = lineOrder++
            });
        }

        // Credit side (Total Salaries Payable)
        entry.Lines.Add(new JournalEntryLine
        {
            AccountId = payableAccountId,
            DebitAmount = 0,
            CreditAmount = payroll.TotalNetSalary,
            BaseDebitAmount = 0,
            BaseCreditAmount = Math.Round(payroll.TotalNetSalary * baseCurr.ExchangeRate, 4),
            Description = $"الرواتب والأجور المستحقة للموظفين - شهر {payroll.PeriodName}",
            LineOrder = lineOrder++
        });

        // Add Journal Entry to database
        _context.JournalEntries.Add(entry);
        
        // Link to Payroll and update status
        payroll.Status = PayrollStatus.Approved;
        payroll.JournalEntry = entry;
        payroll.UpdatedAt = DateTime.UtcNow;
        payroll.UpdatedBy = request.Username;

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
