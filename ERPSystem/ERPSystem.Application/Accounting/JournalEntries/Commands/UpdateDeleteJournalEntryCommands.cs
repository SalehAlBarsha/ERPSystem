using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.JournalEntries.Commands;

// === UPDATE COMMAND ===
public class UpdateJournalEntryCommand : IRequest<bool>
{
    public int Id { get; set; }
    public DateTime EntryDate { get; set; }
    public string Description { get; set; } = string.Empty;
    public string? Reference { get; set; }
    public int CurrencyId { get; set; }
    public decimal ExchangeRate { get; set; } = 1m;
    public List<JournalEntryLineInput> Lines { get; set; } = new();
    public bool IsCostCenterDistribution { get; set; }
}

public class UpdateJournalEntryCommandHandler : IRequestHandler<UpdateJournalEntryCommand, bool>
{
    private readonly IERPDbContext _context;
    public UpdateJournalEntryCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(UpdateJournalEntryCommand request, CancellationToken cancellationToken)
    {
        var entry = await _context.JournalEntries
            .Include(j => j.Lines)
            .FirstOrDefaultAsync(j => j.Id == request.Id, cancellationToken);

        if (entry == null) throw new Exception("القيد غير موجود.");
        if (entry.Status == JournalEntryStatus.Voided) throw new Exception("لا يمكن تعديل قيد ملغي.");

        var settings = await _context.AccountingSettings.FirstOrDefaultAsync(cancellationToken);
        bool allowEdit = settings?.AllowEditPostedEntries ?? false;

        if (entry.Status == JournalEntryStatus.Posted && !allowEdit)
            throw new Exception("لا يمكن تعديل قيد مرحّل. يرجى إلغاء الترحيل أولاً أو تفعيل خيار تعديل القيود المرحلة من الإعدادات.");

        // Get fiscal period containing entry date and verify it is open
        var fiscalPeriod = await _context.FiscalPeriods
            .Include(p => p.FiscalYear)
            .FirstOrDefaultAsync(p => p.StartDate <= request.EntryDate && p.EndDate >= request.EntryDate, cancellationToken);

        if (fiscalPeriod == null)
            throw new Exception($"لا توجد فترة مالية تغطي التاريخ {request.EntryDate:yyyy/MM/dd}. يرجى إنشاء فترة مالية أولاً.");

        if (fiscalPeriod.IsClosed || fiscalPeriod.FiscalYear.IsClosed)
            throw new Exception("الفترة المالية أو السنة المالية للفترة المحددة مغلقة. لا يمكن حفظ التعديل.");

        // Validate
        if (request.Lines.Count < 2) throw new Exception("القيد يجب أن يحتوي على سطرين على الأقل.");
        var totalDebit = request.Lines.Sum(l => l.DebitAmount);
        var totalCredit = request.Lines.Sum(l => l.CreditAmount);
        if (totalDebit != totalCredit) throw new Exception($"القيد غير متوازن. المدين ({totalDebit:N2}) ≠ الدائن ({totalCredit:N2}).");
        if (totalDebit == 0) throw new Exception("إجمالي القيد يجب أن يكون أكبر من صفر.");

        // Validate no summary accounts
        var accountIds = request.Lines.Select(l => l.AccountId).Distinct().ToList();
        var summaryAccounts = await _context.Accounts
            .Where(a => accountIds.Contains(a.Id) && a.IsSummary)
            .ToListAsync(cancellationToken);
        if (summaryAccounts.Any())
            throw new Exception($"لا يمكن الترحيل على حساب تجميعي: {string.Join(", ", summaryAccounts.Select(a => a.AccountNameAr))}");

        var currencyId = request.CurrencyId;
        var exchangeRate = request.ExchangeRate;
        if (currencyId == 0)
        {
            var baseCurr = await _context.Currencies.FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken);
            if (baseCurr == null) throw new Exception("لا توجد عملة أساسية. يرجى إضافة عملة من الإعدادات.");
            currencyId = baseCurr.Id;
            exchangeRate = baseCurr.ExchangeRate;
        }

        // Update header
        entry.EntryDate = request.EntryDate;
        entry.Description = request.Description;
        entry.Reference = request.Reference;
        entry.CurrencyId = currencyId;
        entry.ExchangeRate = exchangeRate;
        entry.FiscalPeriodId = fiscalPeriod.Id;
        entry.UpdatedAt = DateTime.UtcNow;

        // Remove old lines and add new ones
        _context.JournalEntryLines.RemoveRange(entry.Lines);
        
        foreach (var (line, index) in request.Lines.Select((l, i) => (l, i)))
        {
            _context.JournalEntryLines.Add(new Domain.Accounting.Entities.JournalEntryLine
            {
                JournalEntryId = entry.Id,
                AccountId = line.AccountId,
                DebitAmount = line.DebitAmount,
                CreditAmount = line.CreditAmount,
                BaseDebitAmount = line.DebitAmount * exchangeRate,
                BaseCreditAmount = line.CreditAmount * exchangeRate,
                Description = line.Description,
                LineOrder = index + 1,
                CostCenterId = line.CostCenterId,
                CustomerId = line.CustomerId,
                VendorId = line.VendorId
            });
        }

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}

// === DELETE COMMAND ===
public class DeleteJournalEntryCommand : IRequest<bool>
{
    public int Id { get; set; }
}

public class DeleteJournalEntryCommandHandler : IRequestHandler<DeleteJournalEntryCommand, bool>
{
    private readonly IERPDbContext _context;
    public DeleteJournalEntryCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(DeleteJournalEntryCommand request, CancellationToken cancellationToken)
    {
        var entry = await _context.JournalEntries
            .Include(j => j.Lines)
            .FirstOrDefaultAsync(j => j.Id == request.Id, cancellationToken);

        if (entry == null) throw new Exception("القيد غير موجود.");

        var isLinkedToVoucher = await _context.Vouchers.AnyAsync(v => v.JournalEntryId == request.Id, cancellationToken);
        if (isLinkedToVoucher)
        {
            throw new Exception("لا يمكن حذف هذا القيد لارتباطه بحركة سند (قبض/صرف). يرجى حذف السند الأساسي أولاً.");
        }

        var settings = await _context.AccountingSettings.FirstOrDefaultAsync(cancellationToken);
        bool allowEdit = settings?.AllowEditPostedEntries ?? false;

        if (entry.Status == JournalEntryStatus.Posted && !allowEdit)
            throw new Exception("لا يمكن حذف قيد مرحّل. يرجى إلغاء الترحيل أولاً أو تفعيل خيار تعديل القيود المرحلة من الإعدادات.");

        // Check if period is closed
        var fiscalPeriod = await _context.FiscalPeriods
            .Include(p => p.FiscalYear)
            .FirstOrDefaultAsync(p => p.Id == entry.FiscalPeriodId, cancellationToken);

        if (fiscalPeriod != null && (fiscalPeriod.IsClosed || fiscalPeriod.FiscalYear.IsClosed))
            throw new Exception("لا يمكن حذف قيد في فترة مالية أو سنة مالية مغلقة.");

        _context.JournalEntryLines.RemoveRange(entry.Lines);
        _context.JournalEntries.Remove(entry);
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
