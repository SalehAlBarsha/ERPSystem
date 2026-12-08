using ERPSystem.Application.Accounting.Services;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.Vouchers.Commands;

public class CollectCheckVoucherCommand : IRequest<int>
{
    public int VoucherId { get; set; }
    public DateTime ClearDate { get; set; } = DateTime.Today;
    public int? BankId { get; set; }
    public string? Notes { get; set; }
}

public class CollectCheckVoucherCommandHandler : IRequestHandler<CollectCheckVoucherCommand, int>
{
    private readonly IERPDbContext _context;
    private readonly ICurrentUserService? _currentUserService;

    public CollectCheckVoucherCommandHandler(IERPDbContext context, ICurrentUserService? currentUserService = null)
    {
        _context = context;
        _currentUserService = currentUserService;
    }

    public async Task<int> Handle(CollectCheckVoucherCommand request, CancellationToken cancellationToken)
    {
        var voucher = await _context.Vouchers
            .Include(v => v.JournalEntry)
                .ThenInclude(je => je!.Lines)
            .FirstOrDefaultAsync(v => v.Id == request.VoucherId, cancellationToken)
            ?? throw new Exception("السند غير موجود.");

        if (voucher.PaymentMethod != PaymentMethod.Check)
            throw new Exception("هذا السند ليس سند شيك.");

        if (voucher.CheckStatus != CheckStatus.UnderCollection)
            throw new Exception("الشيك ليس في حالة تحت التحصيل / قيد الصرف.");

        if (voucher.JournalEntry == null || voucher.JournalEntry.Status != JournalEntryStatus.Posted)
            throw new Exception("يجب ترحيل قيد السند الأساسي أولاً قبل تحصيل أو صرف الشيك.");

        var targetBankId = request.BankId ?? voucher.BankId
            ?? throw new Exception("يرجى تحديد البنك للتحصيل.");

        var bank = await _context.Banks.AsNoTracking().FirstOrDefaultAsync(b => b.Id == targetBankId, cancellationToken)
            ?? throw new Exception("البنك المحدد غير موجود.");
        if (!bank.IsActive) throw new Exception("البنك المحدد غير نشط.");

        if (_currentUserService != null && !_currentUserService.IsSystemAdmin && !string.IsNullOrEmpty(_currentUserService.UserId))
        {
            var hasBankAccess = await _context.UserBanks.AsNoTracking()
                .AnyAsync(ub => ub.BankId == bank.Id && ub.UserId == _currentUserService.UserId, cancellationToken);
            if (!hasBankAccess)
                throw new UnauthorizedAccessException("ليس لديك صلاحية استخدام هذا البنك للتحصيل.");
        }

        var period = await AccountingTreeHelper.GetOpenFiscalPeriodAsync(_context, request.ClearDate, cancellationToken);
        var baseCurr = await _context.Currencies.AsNoTracking().FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken)
            ?? throw new Exception("لا توجد عملة أساسية.");

        // Determine intermediary account from original JE header line
        int intermediaryAccountId;
        if (voucher.VoucherType == VoucherType.Receipt)
        {
            intermediaryAccountId = voucher.JournalEntry.Lines.FirstOrDefault(l => l.DebitAmount > 0)?.AccountId
                ?? voucher.AccountId;
        }
        else
        {
            intermediaryAccountId = voucher.JournalEntry.Lines.FirstOrDefault(l => l.CreditAmount > 0)?.AccountId
                ?? voucher.AccountId;
        }

        var entryNumber = await AccountingTreeHelper.GetNextJournalEntryNumberAsync(_context, cancellationToken);
        var desc = voucher.VoucherType == VoucherType.Receipt
            ? $"تحصيل شيك رقم {voucher.CheckNumber} (سند {voucher.VoucherNumber})"
            : $"صرف شيك رقم {voucher.CheckNumber} (سند {voucher.VoucherNumber})";
        if (!string.IsNullOrWhiteSpace(request.Notes))
            desc += $" - {request.Notes}";

        var clearingJe = new JournalEntry
        {
            EntryNumber = entryNumber,
            EntryDate = request.ClearDate,
            Description = desc,
            Reference = voucher.VoucherNumber,
            Status = JournalEntryStatus.Posted,
            FiscalPeriodId = period.Id,
            CurrencyId = baseCurr.Id,
            ExchangeRate = 1m,
            PostedAt = DateTime.UtcNow,
            PostedBy = _currentUserService?.Username ?? "System",
            CreatedAt = DateTime.UtcNow,
            Lines = voucher.VoucherType == VoucherType.Receipt
                ? new List<JournalEntryLine>
                {
                    new JournalEntryLine { AccountId = bank.AccountId, DebitAmount = voucher.TotalAmount, BaseDebitAmount = voucher.TotalAmount, Description = desc, LineOrder = 1 },
                    new JournalEntryLine { AccountId = intermediaryAccountId, CreditAmount = voucher.TotalAmount, BaseCreditAmount = voucher.TotalAmount, Description = desc, LineOrder = 2 }
                }
                : new List<JournalEntryLine>
                {
                    new JournalEntryLine { AccountId = intermediaryAccountId, DebitAmount = voucher.TotalAmount, BaseDebitAmount = voucher.TotalAmount, Description = desc, LineOrder = 1 },
                    new JournalEntryLine { AccountId = bank.AccountId, CreditAmount = voucher.TotalAmount, BaseCreditAmount = voucher.TotalAmount, Description = desc, LineOrder = 2 }
                }
        };

        _context.JournalEntries.Add(clearingJe);
        voucher.BankId = bank.Id;
        voucher.AccountId = bank.AccountId;
        voucher.CheckStatus = CheckStatus.Collected;
        voucher.CheckClearedDate = request.ClearDate;
        voucher.CheckClearingJournalEntry = clearingJe;
        voucher.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
        return clearingJe.Id;
    }
}

public class BounceCheckVoucherCommand : IRequest<int>
{
    public int VoucherId { get; set; }
    public DateTime BounceDate { get; set; } = DateTime.Today;
    public string Reason { get; set; } = string.Empty;
}

public class BounceCheckVoucherCommandHandler : IRequestHandler<BounceCheckVoucherCommand, int>
{
    private readonly IERPDbContext _context;
    private readonly ICurrentUserService? _currentUserService;

    public BounceCheckVoucherCommandHandler(IERPDbContext context, ICurrentUserService? currentUserService = null)
    {
        _context = context;
        _currentUserService = currentUserService;
    }

    public async Task<int> Handle(BounceCheckVoucherCommand request, CancellationToken cancellationToken)
    {
        var voucher = await _context.Vouchers
            .Include(v => v.Lines)
            .Include(v => v.Allocations)
            .Include(v => v.JournalEntry)
                .ThenInclude(je => je!.Lines)
            .FirstOrDefaultAsync(v => v.Id == request.VoucherId, cancellationToken)
            ?? throw new Exception("السند غير موجود.");

        if (voucher.PaymentMethod != PaymentMethod.Check)
            throw new Exception("هذا السند ليس سند شيك.");

        if (voucher.CheckStatus != CheckStatus.UnderCollection)
            throw new Exception("لا يمكن تسجيل ارتداد شيك إلا إذا كان في حالة تحت التحصيل / قيد الصرف.");

        if (voucher.JournalEntry == null || voucher.JournalEntry.Status != JournalEntryStatus.Posted)
            throw new Exception("يجب أن يكون قيد السند الأساسي مرحلاً.");

        var period = await AccountingTreeHelper.GetOpenFiscalPeriodAsync(_context, request.BounceDate, cancellationToken);
        var baseCurr = await _context.Currencies.AsNoTracking().FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken)
            ?? throw new Exception("لا توجد عملة أساسية.");

        var entryNumber = await AccountingTreeHelper.GetNextJournalEntryNumberAsync(_context, cancellationToken);
        var desc = $"ارتداد شيك رقم {voucher.CheckNumber} (سند {voucher.VoucherNumber})";
        if (!string.IsNullOrWhiteSpace(request.Reason))
            desc += $" - السبب: {request.Reason}";

        // Reverse all lines of the original voucher JE
        var reversalLines = voucher.JournalEntry.Lines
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
                Description = desc,
                LineOrder = idx + 1
            }).ToList();

        var bounceJe = new JournalEntry
        {
            EntryNumber = entryNumber,
            EntryDate = request.BounceDate,
            Description = desc,
            Reference = voucher.VoucherNumber,
            Status = JournalEntryStatus.Posted,
            FiscalPeriodId = period.Id,
            CurrencyId = baseCurr.Id,
            ExchangeRate = 1m,
            PostedAt = DateTime.UtcNow,
            PostedBy = _currentUserService?.Username ?? "System",
            CreatedAt = DateTime.UtcNow,
            Lines = reversalLines
        };

        _context.JournalEntries.Add(bounceJe);
        await PartyBalanceService.ApplyJournalEntryToPartiesAsync(_context, bounceJe, isReversal: false, "CheckBounce", cancellationToken);
        if (voucher.Allocations.Any())
        {
            await VoucherAllocationHelper.ApplyAllocationsListAsync(_context, voucher.Allocations, isReversal: true, cancellationToken);
        }

        voucher.CheckStatus = CheckStatus.Bounced;
        voucher.CheckClearedDate = request.BounceDate;
        voucher.CheckBounceReason = request.Reason;
        voucher.CheckClearingJournalEntry = bounceJe;
        voucher.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
        return bounceJe.Id;
    }
}
