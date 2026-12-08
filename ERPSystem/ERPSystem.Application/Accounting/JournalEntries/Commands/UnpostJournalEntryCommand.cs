using ERPSystem.Application.Accounting.Services;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.JournalEntries.Commands;

public class UnpostJournalEntryCommand : IRequest<bool>
{
    public int Id { get; set; }
}

public class UnpostJournalEntryCommandHandler : IRequestHandler<UnpostJournalEntryCommand, bool>
{
    private readonly IERPDbContext _context;

    public UnpostJournalEntryCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(UnpostJournalEntryCommand request, CancellationToken cancellationToken)
    {
        var entry = await _context.JournalEntries
            .Include(j => j.Lines)
            .Include(j => j.FiscalPeriod)
                .ThenInclude(p => p.FiscalYear)
            .FirstOrDefaultAsync(j => j.Id == request.Id, cancellationToken);

        if (entry == null)
            throw new Exception("القيد غير موجود.");

        if (entry.Status != JournalEntryStatus.Posted)
            throw new Exception("القيد ليس مرحلاً لتتمكن من استرجاعه.");

        if (entry.FiscalPeriod != null && (entry.FiscalPeriod.IsClosed || entry.FiscalPeriod.FiscalYear.IsClosed))
            throw new Exception("لا يمكن استرجاع قيد في فترة مالية أو سنة مالية مغلقة.");

        bool linkedToModule =
            await _context.SalesInvoices.AsNoTracking().AnyAsync(i => i.JournalEntryId == entry.Id, cancellationToken) ||
            await _context.PosSessions.AsNoTracking().AnyAsync(s => s.JournalEntryId == entry.Id || s.CogsJournalEntryId == entry.Id, cancellationToken) ||
            await _context.InventoryMovements.AsNoTracking().AnyAsync(m => m.JournalEntryId == entry.Id, cancellationToken) ||
            await _context.Payrolls.AsNoTracking().AnyAsync(p => p.JournalEntryId == entry.Id, cancellationToken) ||
            await _context.ClearingTransactions.AsNoTracking().AnyAsync(c => c.JournalEntryId == entry.Id, cancellationToken) ||
            await _context.TradeInTransactions.AsNoTracking().AnyAsync(t => t.JournalEntryId == entry.Id, cancellationToken) ||
            await _context.PurchaseInvoices.AsNoTracking().AnyAsync(pi => pi.JournalEntryId == entry.Id, cancellationToken) ||
            await _context.FiscalYears.AsNoTracking().AnyAsync(y => y.ClosingJournalEntryId == entry.Id || y.OpeningJournalEntryId == entry.Id, cancellationToken);

        if (linkedToModule)
            throw new Exception("لا يمكن إلغاء ترحيل قيد مرتبط بحركة في مديول آخر أو إقفال سنة مالية. يرجى الإلغاء من المستند الأساسي.");

        bool isVoucher = await _context.Vouchers.AsNoTracking().AnyAsync(v => v.JournalEntryId == entry.Id, cancellationToken);
        await PartyBalanceService.ApplyJournalEntryToPartiesAsync(
            _context,
            entry,
            isReversal: true,
            isVoucher ? "Voucher" : "JournalEntry",
            cancellationToken);

        if (isVoucher)
        {
            await VoucherAllocationHelper.ApplyByJournalEntryIdAsync(_context, entry.Id, isReversal: true, cancellationToken);
        }

        entry.Status = JournalEntryStatus.Draft;
        entry.PostedAt = null;
        entry.PostedBy = null;
        entry.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
