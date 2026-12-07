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

        if (payroll.Status != PayrollStatus.Draft)
        {
            throw new InvalidOperationException("مسير الرواتب معتمد أو مدفوع بالفعل.");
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

        // Validate CostCenters used in payroll lines (active & leaf)
        var costCenterIds = payroll.Lines
            .Where(l => l.Employee.CostCenterId.HasValue)
            .Select(l => l.Employee.CostCenterId!.Value)
            .Distinct()
            .ToList();
        if (costCenterIds.Any())
        {
            var ccs = await _context.CostCenters
                .AsNoTracking()
                .Where(c => costCenterIds.Contains(c.Id))
                .ToListAsync(cancellationToken);
            if (ccs.Count != costCenterIds.Count || ccs.Any(c => !c.IsActive))
                throw new InvalidOperationException("أحد مراكز التكلفة المرتبطة بالموظفين غير موجود أو غير نشط.");

            var hasChildren = await _context.CostCenters
                .AsNoTracking()
                .AnyAsync(c => c.ParentId.HasValue && costCenterIds.Contains(c.ParentId.Value), cancellationToken);
            if (hasChildren)
                throw new InvalidOperationException("أحد مراكز التكلفة المرتبطة بالموظفين مركز رئيسي (غير فرعي) ولا يجوز الترحيل عليه.");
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

        var totalBaseDebit = entry.Lines.Sum(l => l.BaseDebitAmount);
        var totalBaseCredit = entry.Lines.Sum(l => l.BaseCreditAmount);
        if (Math.Abs(totalBaseDebit - totalBaseCredit) > 0.0001m)
        {
            throw new InvalidOperationException($"قيد استحقاق الرواتب غير متوازن (المدين: {totalBaseDebit:N4}، الدائن: {totalBaseCredit:N4}). يرجى مراجعة صافي الرواتب للموظفين.");
        }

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

public class PayPayrollCommand : IRequest<int>
{
    public int PayrollId { get; set; }
    public ERPSystem.Domain.Accounting.Enums.PaymentMethod PaymentMethod { get; set; } = ERPSystem.Domain.Accounting.Enums.PaymentMethod.Safe;
    public int? SafeId { get; set; }
    public int? BankId { get; set; }
    public DateTime? PaymentDate { get; set; }
    public string Username { get; set; } = string.Empty;
    public string? CurrentUserId { get; set; }
    public bool IsAdmin { get; set; } = true;
}

public class PayPayrollCommandHandler : IRequestHandler<PayPayrollCommand, int>
{
    private readonly IERPDbContext _context;

    public PayPayrollCommandHandler(IERPDbContext context) => _context = context;

    public async Task<int> Handle(PayPayrollCommand request, CancellationToken cancellationToken)
    {
        var payroll = await _context.Payrolls
            .FirstOrDefaultAsync(p => p.Id == request.PayrollId, cancellationToken)
            ?? throw new InvalidOperationException("مسير الرواتب المحدّد غير موجود.");

        if (payroll.Status == PayrollStatus.Draft)
            throw new InvalidOperationException("يجب اعتماد مسير الرواتب وترحيل الاستحقاق أولاً قبل الصرف.");
        if (payroll.Status == PayrollStatus.Paid)
            throw new InvalidOperationException("تم صرف مسير الرواتب مسبقاً.");
        if (payroll.TotalNetSalary <= 0)
            throw new InvalidOperationException("صافي قيمة مسير الرواتب يجب أن يكون أكبر من الصفر.");

        var payableSetting = await _context.SystemSettings
            .FirstOrDefaultAsync(s => s.Key == "PayrollPayableAccountId", cancellationToken);
        if (payableSetting == null || !int.TryParse(payableSetting.Value, out int payableAccountId) || payableAccountId <= 0)
            throw new InvalidOperationException("يرجى ربط حساب الرواتب المستحقة أولاً من إعدادات النظام.");

        var payableAccount = await _context.Accounts.FindAsync(new object[] { payableAccountId }, cancellationToken);
        if (payableAccount == null || !payableAccount.IsActive || payableAccount.IsSummary)
            throw new InvalidOperationException("حساب الرواتب المستحقة غير صالح أو غير نشط.");

        var payDate = request.PaymentDate?.Date ?? DateTime.Today;
        var fiscalPeriod = await AccountingTreeHelper.GetOpenFiscalPeriodAsync(_context, payDate, cancellationToken);
        var baseCurr = await _context.Currencies.FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken)
            ?? throw new InvalidOperationException("لم يتم تحديد عملة أساسية للنظام.");

        int sourceAccountId;
        int? usedSafeId = null;
        int? usedBankId = null;

        if (request.PaymentMethod == ERPSystem.Domain.Accounting.Enums.PaymentMethod.Bank || request.BankId.HasValue)
        {
            if (!request.BankId.HasValue)
                throw new InvalidOperationException("يرجى تحديد البنك المصرف منه.");

            var bank = await _context.Banks.FirstOrDefaultAsync(b => b.Id == request.BankId.Value && b.IsActive, cancellationToken)
                ?? throw new InvalidOperationException("البنك المحدد غير موجود أو غير نشط.");
            if (!request.IsAdmin && !string.IsNullOrEmpty(request.CurrentUserId))
            {
                var hasAccess = await _context.UserBanks.AnyAsync(ub => ub.UserId == request.CurrentUserId && ub.BankId == bank.Id, cancellationToken);
                if (!hasAccess)
                    throw new UnauthorizedAccessException("ليس لديك صلاحية الصرف من هذا البنك.");
            }
            sourceAccountId = bank.AccountId;
            usedBankId = bank.Id;
        }
        else
        {
            if (!request.SafeId.HasValue)
                throw new InvalidOperationException("يرجى تحديد الخزينة المصرف منها.");

            var safe = await _context.Safes.FirstOrDefaultAsync(s => s.Id == request.SafeId.Value && s.IsActive, cancellationToken)
                ?? throw new InvalidOperationException("الخزينة المحددة غير موجودة أو غير نشطة.");
            if (!request.IsAdmin && !string.IsNullOrEmpty(request.CurrentUserId))
            {
                var hasAccess = await _context.UserSafes.AnyAsync(us => us.UserId == request.CurrentUserId && us.SafeId == safe.Id, cancellationToken);
                if (!hasAccess)
                    throw new UnauthorizedAccessException("ليس لديك صلاحية الصرف من هذه الخزينة.");
            }
            sourceAccountId = safe.AccountId;
            usedSafeId = safe.Id;
        }

        var jeNumber = await AccountingTreeHelper.GetNextJournalEntryNumberAsync(_context, cancellationToken);
        var je = new JournalEntry
        {
            EntryNumber = jeNumber,
            EntryDate = payDate,
            Description = $"سند صرف رواتب الموظفين - شهر {payroll.PeriodName}",
            Reference = $"PR-PAY-{payroll.Id}",
            Status = JournalEntryStatus.Posted,
            PostedAt = DateTime.UtcNow,
            PostedBy = request.Username,
            FiscalPeriodId = fiscalPeriod.Id,
            CurrencyId = baseCurr.Id,
            ExchangeRate = 1m,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = request.Username,
            Lines =
            {
                new JournalEntryLine
                {
                    AccountId = payableAccountId,
                    DebitAmount = payroll.TotalNetSalary,
                    BaseDebitAmount = payroll.TotalNetSalary,
                    Description = $"سداد رواتب مستحقة - {payroll.PeriodName}",
                    LineOrder = 1
                },
                new JournalEntryLine
                {
                    AccountId = sourceAccountId,
                    CreditAmount = payroll.TotalNetSalary,
                    BaseCreditAmount = payroll.TotalNetSalary,
                    Description = $"صرف رواتب - {payroll.PeriodName}",
                    LineOrder = 2
                }
            }
        };

        var voucherNumber = await VoucherValidationHelper.GenerateNextVoucherNumberAsync(_context, VoucherType.Payment, payDate, cancellationToken);
        var voucher = new Voucher
        {
            VoucherNumber = voucherNumber,
            VoucherType = VoucherType.Payment,
            VoucherDate = payDate,
            TotalAmount = payroll.TotalNetSalary,
            Description = $"صرف مسير رواتب شهر {payroll.PeriodName}",
            Reference = $"PR-{payroll.Id}",
            PaymentMethod = usedBankId.HasValue ? ERPSystem.Domain.Accounting.Enums.PaymentMethod.Bank : ERPSystem.Domain.Accounting.Enums.PaymentMethod.Safe,
            AccountId = sourceAccountId,
            SafeId = usedSafeId,
            BankId = usedBankId,
            JournalEntry = je,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = request.Username,
            Lines =
            {
                new VoucherLine
                {
                    AccountId = payableAccountId,
                    Amount = payroll.TotalNetSalary,
                    Description = $"سداد مستحقات مسير الرواتب - {payroll.PeriodName}"
                }
            }
        };

        _context.JournalEntries.Add(je);
        _context.Vouchers.Add(voucher);

        payroll.Status = PayrollStatus.Paid;
        payroll.UpdatedAt = DateTime.UtcNow;
        payroll.UpdatedBy = request.Username;

        await _context.SaveChangesAsync(cancellationToken);
        return voucher.Id;
    }
}
