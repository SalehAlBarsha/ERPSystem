using ERPSystem.Application.Accounting.Services;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.JournalEntries.Commands;

public class ReverseJournalEntryCommand : IRequest<int>
{
    public int Id { get; set; }
    public DateTime ReversalDate { get; set; } = DateTime.Today;
    public bool MarkOriginalAsVoided { get; set; } = false;
    public string? Notes { get; set; }
}

public class ReverseJournalEntryCommandHandler : IRequestHandler<ReverseJournalEntryCommand, int>
{
    private readonly IERPDbContext _context;
    private readonly ICurrentUserService? _currentUserService;

    public ReverseJournalEntryCommandHandler(IERPDbContext context, ICurrentUserService? currentUserService = null)
    {
        _context = context;
        _currentUserService = currentUserService;
    }

    public async Task<int> Handle(ReverseJournalEntryCommand request, CancellationToken cancellationToken)
    {
        if (request.MarkOriginalAsVoided)
            throw new Exception("لا يمكن تحويل القيد الأصلي إلى ملغي عند إنشاء قيد عكسي مرحّل؛ يبقى القيد الأصلي مرحّلاً مع القيد العكسي لتصفير الأثر المحاسبي بدقة.");

        var original = await _context.JournalEntries
            .Include(j => j.Lines)
            .FirstOrDefaultAsync(j => j.Id == request.Id, cancellationToken)
            ?? throw new Exception("القيد غير موجود.");

        if (original.Status != JournalEntryStatus.Posted)
            throw new Exception("لا يمكن عكس قيد غير مرحل.");

        if (original.IsReversal)
            throw new Exception("هذا القيد هو قيد عكسي بالفعل.");

        bool alreadyReversed = await _context.JournalEntries
            .AsNoTracking()
            .AnyAsync(j => j.ReversedFromEntryId == original.Id && j.Status != JournalEntryStatus.Voided, cancellationToken);
        if (alreadyReversed)
            throw new Exception("تم إنشاء قيد عكسي لهذا القيد مسبقاً.");

        bool linkedToModule =
            await _context.SalesInvoices.AsNoTracking().AnyAsync(i => i.JournalEntryId == original.Id, cancellationToken) ||
            await _context.PosSessions.AsNoTracking().AnyAsync(s => s.JournalEntryId == original.Id || s.CogsJournalEntryId == original.Id, cancellationToken) ||
            await _context.InventoryMovements.AsNoTracking().AnyAsync(m => m.JournalEntryId == original.Id, cancellationToken) ||
            await _context.Payrolls.AsNoTracking().AnyAsync(p => p.JournalEntryId == original.Id, cancellationToken) ||
            await _context.ClearingTransactions.AsNoTracking().AnyAsync(c => c.JournalEntryId == original.Id, cancellationToken) ||
            await _context.TradeInTransactions.AsNoTracking().AnyAsync(t => t.JournalEntryId == original.Id, cancellationToken) ||
            await _context.Vouchers.AsNoTracking().AnyAsync(v => v.JournalEntryId == original.Id || v.CheckClearingJournalEntryId == original.Id, cancellationToken) ||
            await _context.PurchaseInvoices.AsNoTracking().AnyAsync(pi => pi.JournalEntryId == original.Id, cancellationToken) ||
            await _context.FiscalYears.AsNoTracking().AnyAsync(y => y.ClosingJournalEntryId == original.Id || y.OpeningJournalEntryId == original.Id, cancellationToken);

        if (linkedToModule)
            throw new Exception("لا يمكن عكس قيد مرتبط بحركة في مديول آخر أو بسند أو بإقفال سنة مالية مباشرة. يرجى تنفيذ الإلغاء من المستند الأساسي.");

        var openPeriod = await AccountingTreeHelper.GetOpenFiscalPeriodAsync(_context, request.ReversalDate, cancellationToken);
        var entryNumber = await AccountingTreeHelper.GetNextJournalEntryNumberAsync(_context, cancellationToken);

        var desc = $"قيد عكسي للقيد رقم {original.EntryNumber}";
        if (!string.IsNullOrWhiteSpace(request.Notes))
            desc += $" - {request.Notes.Trim()}";

        var reversal = new JournalEntry
        {
            EntryNumber = entryNumber,
            EntryDate = request.ReversalDate.Date,
            Description = desc,
            Reference = $"REV-{original.EntryNumber}",
            Status = JournalEntryStatus.Posted,
            FiscalPeriodId = openPeriod.Id,
            CurrencyId = original.CurrencyId,
            ExchangeRate = original.ExchangeRate,
            ReversedFromEntryId = original.Id,
            IsReversal = true,
            PostedAt = DateTime.UtcNow,
            PostedBy = _currentUserService?.Username ?? "System",
            CreatedAt = DateTime.UtcNow,
            Lines = original.Lines
                .OrderBy(l => l.LineOrder)
                .Select((l, idx) => new JournalEntryLine
                {
                    AccountId = l.AccountId,
                    DebitAmount = l.CreditAmount,
                    CreditAmount = l.DebitAmount,
                    BaseDebitAmount = l.BaseCreditAmount,
                    BaseCreditAmount = l.BaseDebitAmount,
                    CostCenterId = l.CostCenterId,
                    CustomerId = l.CustomerId,
                    VendorId = l.VendorId,
                    Description = $"عكس: {l.Description ?? original.Description}",
                    LineOrder = idx + 1
                }).ToList()
        };

        _context.JournalEntries.Add(reversal);
        await PartyBalanceService.ApplyJournalEntryToPartiesAsync(_context, reversal, isReversal: false, "JournalReversal", cancellationToken);

        await _context.SaveChangesAsync(cancellationToken);
        return reversal.Id;
    }
}
