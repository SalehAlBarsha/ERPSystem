using ERPSystem.Application.Accounting.Services;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.JournalEntries.Commands;

public class PostJournalEntryCommand : IRequest<bool>
{
    public int Id { get; set; }
}

public class PostJournalEntryCommandHandler : IRequestHandler<PostJournalEntryCommand, bool>
{
    private readonly IERPDbContext _context;
    private readonly ICurrentUserService? _currentUserService;

    public PostJournalEntryCommandHandler(IERPDbContext context, ICurrentUserService? currentUserService = null)
    {
        _context = context;
        _currentUserService = currentUserService;
    }

    public async Task<bool> Handle(PostJournalEntryCommand request, CancellationToken cancellationToken)
    {
        var entry = await _context.JournalEntries
            .Include(j => j.Lines)
            .Include(j => j.FiscalPeriod)
                .ThenInclude(p => p.FiscalYear)
            .FirstOrDefaultAsync(j => j.Id == request.Id, cancellationToken);

        if (entry == null)
            throw new Exception("القيد غير موجود.");

        if (entry.Status == JournalEntryStatus.Posted)
            throw new Exception("القيد مرحّل بالفعل.");

        if (entry.Status == JournalEntryStatus.Voided)
            throw new Exception("لا يمكن ترحيل قيد ملغي.");

        if (entry.FiscalPeriod == null || entry.FiscalPeriod.IsClosed || entry.FiscalPeriod.FiscalYear.IsClosed)
            throw new Exception("لا يمكن ترحيل قيد في فترة مالية أو سنة مالية مغلقة.");

        if (entry.Lines == null || entry.Lines.Count < 2)
            throw new Exception("القيد يجب أن يحتوي على سطرين على الأقل قبل الترحيل.");

        // Re-validate balance (transaction & base currency)
        var totalDebit = entry.Lines.Sum(l => l.DebitAmount);
        var totalCredit = entry.Lines.Sum(l => l.CreditAmount);
        if (totalDebit != totalCredit || totalDebit <= 0)
            throw new Exception("القيد غير متوازن. لا يمكن الترحيل.");

        var totalBaseDebit = entry.Lines.Sum(l => l.BaseDebitAmount);
        var totalBaseCredit = entry.Lines.Sum(l => l.BaseCreditAmount);
        if (totalBaseDebit != totalBaseCredit)
            throw new Exception("القيد غير متوازن بعملة الأساس. لا يمكن الترحيل.");

        // Re-validate active leaf accounts
        var accountIds = entry.Lines.Select(l => l.AccountId).Distinct().ToList();
        var accounts = await _context.Accounts
            .AsNoTracking()
            .Where(a => accountIds.Contains(a.Id))
            .ToListAsync(cancellationToken);
        if (accounts.Any(a => a.IsSummary || !a.IsActive))
            throw new Exception("لا يمكن الترحيل على حساب تجميعي أو غير نشط.");

        entry.Status = JournalEntryStatus.Posted;
        entry.PostedAt = DateTime.UtcNow;
        entry.PostedBy = _currentUserService?.Username ?? "System";

        // Sync Customer/Vendor balance & ledger if not owned by a module that tracks its own subledger directly on Draft
        bool isVoucher = await _context.Vouchers.AsNoTracking().AnyAsync(v => v.JournalEntryId == entry.Id, cancellationToken);
        bool isSalesOrOther = !isVoucher && (
            await _context.SalesInvoices.AsNoTracking().AnyAsync(i => i.JournalEntryId == entry.Id, cancellationToken) ||
            await _context.ClearingTransactions.AsNoTracking().AnyAsync(c => c.JournalEntryId == entry.Id, cancellationToken) ||
            await _context.TradeInTransactions.AsNoTracking().AnyAsync(t => t.JournalEntryId == entry.Id, cancellationToken));

        if (!isSalesOrOther)
        {
            await PartyBalanceService.ApplyJournalEntryToPartiesAsync(
                _context,
                entry,
                isReversal: false,
                isVoucher ? "Voucher" : "JournalEntry",
                cancellationToken);
        }

        if (isVoucher)
        {
            await VoucherAllocationHelper.ApplyByJournalEntryIdAsync(_context, entry.Id, isReversal: false, cancellationToken);
        }

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
