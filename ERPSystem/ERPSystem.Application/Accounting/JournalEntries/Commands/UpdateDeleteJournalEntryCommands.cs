using ERPSystem.Application.Accounting.Services;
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

        var isLinkedToVoucher = await _context.Vouchers.AsNoTracking().AnyAsync(v => v.JournalEntryId == request.Id, cancellationToken);
        if (isLinkedToVoucher && !request.IsCostCenterDistribution)
            throw new Exception("لا يمكن تعديل القيد المرتبط بسند مباشرة. يرجى التعديل من شاشة السند الأساسي.");

        var settings = await _context.AccountingSettings.AsNoTracking().FirstOrDefaultAsync(cancellationToken);
        bool allowEdit = settings?.AllowEditPostedEntries ?? false;

        if (entry.Status == JournalEntryStatus.Posted && !allowEdit && !request.IsCostCenterDistribution)
            throw new Exception("لا يمكن تعديل قيد مرحّل. يرجى إلغاء الترحيل أولاً أو تفعيل خيار تعديل القيود المرحلة من الإعدادات.");

        if (!request.IsCostCenterDistribution && string.IsNullOrWhiteSpace(request.Description))
            throw new Exception("البيان العام للقيد مطلوب.");

        var fiscalPeriod = await AccountingTreeHelper.GetOpenFiscalPeriodAsync(_context, request.EntryDate, cancellationToken);
        await JournalEntryValidationHelper.ValidateLinesAsync(_context, request.Lines, cancellationToken);

        if (request.IsCostCenterDistribution)
        {
            var oldTotalDebit = entry.Lines.Sum(l => l.DebitAmount);
            var newTotalDebit = request.Lines.Sum(l => l.DebitAmount);
            if (oldTotalDebit != newTotalDebit)
                throw new Exception("توزيع مراكز التكلفة لا يمكن أن يغير إجمالي القيد.");

            var oldAccounts = entry.Lines.Select(l => l.AccountId).Distinct().OrderBy(x => x).ToList();
            var newAccounts = request.Lines.Select(l => l.AccountId).Distinct().OrderBy(x => x).ToList();
            if (!oldAccounts.SequenceEqual(newAccounts))
                throw new Exception("توزيع مراكز التكلفة لا يمكن أن يغير حسابات القيد.");
        }

        var (currencyId, exchangeRate, fractionDigits) =
            await JournalEntryValidationHelper.ValidateAndBuildCurrencyAsync(_context, request.CurrencyId, request.ExchangeRate, cancellationToken);

        bool resyncPostedParties = entry.Status == JournalEntryStatus.Posted && !request.IsCostCenterDistribution;
        if (resyncPostedParties)
        {
            await PartyBalanceService.ApplyJournalEntryToPartiesAsync(_context, entry, isReversal: true, "JournalEntry-Edit", cancellationToken);
        }

        if (!request.IsCostCenterDistribution)
        {
            entry.EntryDate = request.EntryDate;
            entry.Description = request.Description.Trim();
            entry.Reference = request.Reference;
            entry.CurrencyId = currencyId;
            entry.ExchangeRate = exchangeRate;
            entry.FiscalPeriodId = fiscalPeriod.Id;
        }
        entry.UpdatedAt = DateTime.UtcNow;

        _context.JournalEntryLines.RemoveRange(entry.Lines);
        var newLines = JournalEntryValidationHelper.BuildBalancedLines(request.Lines, entry.ExchangeRate, fractionDigits, entry.Id);
        foreach (var line in newLines)
        {
            _context.JournalEntryLines.Add(line);
        }

        if (resyncPostedParties)
        {
            entry.Lines = newLines;
            await PartyBalanceService.ApplyJournalEntryToPartiesAsync(_context, entry, isReversal: false, "JournalEntry-Edit", cancellationToken);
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

        var isLinkedToVoucher = await _context.Vouchers.AsNoTracking().AnyAsync(v => v.JournalEntryId == request.Id || v.CheckClearingJournalEntryId == request.Id, cancellationToken);
        if (isLinkedToVoucher)
            throw new Exception("لا يمكن حذف هذا القيد لارتباطه بحركة سند (قبض/صرف). يرجى حذف السند الأساسي أولاً.");

        bool hasOtherDependent =
            await _context.SalesInvoices.AsNoTracking().AnyAsync(i => i.JournalEntryId == request.Id, cancellationToken) ||
            await _context.PosSessions.AsNoTracking().AnyAsync(s => s.JournalEntryId == request.Id || s.CogsJournalEntryId == request.Id, cancellationToken) ||
            await _context.InventoryMovements.AsNoTracking().AnyAsync(m => m.JournalEntryId == request.Id, cancellationToken) ||
            await _context.Payrolls.AsNoTracking().AnyAsync(p => p.JournalEntryId == request.Id, cancellationToken) ||
            await _context.ClearingTransactions.AsNoTracking().AnyAsync(c => c.JournalEntryId == request.Id, cancellationToken) ||
            await _context.TradeInTransactions.AsNoTracking().AnyAsync(t => t.JournalEntryId == request.Id, cancellationToken) ||
            await _context.FiscalYears.AsNoTracking().AnyAsync(y => y.ClosingJournalEntryId == request.Id || y.OpeningJournalEntryId == request.Id, cancellationToken);

        if (hasOtherDependent)
            throw new Exception("لا يمكن حذف هذا القيد لارتباطه بمستند أو حركة في مديول آخر.");

        var settings = await _context.AccountingSettings.AsNoTracking().FirstOrDefaultAsync(cancellationToken);
        bool allowEdit = settings?.AllowEditPostedEntries ?? false;

        if (entry.Status == JournalEntryStatus.Posted && !allowEdit)
            throw new Exception("لا يمكن حذف قيد مرحّل. يرجى إلغاء الترحيل أولاً أو تفعيل خيار تعديل القيود المرحلة من الإعدادات.");

        var fiscalPeriod = await _context.FiscalPeriods
            .Include(p => p.FiscalYear)
            .FirstOrDefaultAsync(p => p.Id == entry.FiscalPeriodId, cancellationToken);

        if (fiscalPeriod != null && (fiscalPeriod.IsClosed || fiscalPeriod.FiscalYear.IsClosed))
            throw new Exception("لا يمكن حذف قيد في فترة مالية أو سنة مالية مغلقة.");

        if (entry.Status == JournalEntryStatus.Posted)
        {
            await PartyBalanceService.ApplyJournalEntryToPartiesAsync(_context, entry, isReversal: true, "JournalEntry-Delete", cancellationToken);
        }

        var entryAttachments = _context.AccountingAttachments.Where(a => a.JournalEntryId == entry.Id);
        _context.AccountingAttachments.RemoveRange(entryAttachments);
        _context.JournalEntryLines.RemoveRange(entry.Lines);
        _context.JournalEntries.Remove(entry);
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
