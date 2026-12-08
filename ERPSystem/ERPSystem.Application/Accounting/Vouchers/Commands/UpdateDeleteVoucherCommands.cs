using ERPSystem.Application.Accounting.Services;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.Vouchers.Commands;

public class UpdateVoucherLineCommand
{
    public int AccountId { get; set; }
    public int? CustomerId { get; set; }
    public int? VendorId { get; set; }
    public int? CostCenterId { get; set; }
    public decimal Amount { get; set; }
    public string Description { get; set; } = string.Empty;
}

public class UpdateVoucherCommand : IRequest<bool>
{
    public int Id { get; set; }
    public DateTime VoucherDate { get; set; }
    public decimal TotalAmount { get; set; }
    public string Description { get; set; } = string.Empty;
    public string Reference { get; set; } = string.Empty;
    
    public PaymentMethod PaymentMethod { get; set; }
    public int AccountId { get; set; } 
    public int? SafeId { get; set; }
    public int? BankId { get; set; }
    public int? CurrencyId { get; set; }
    public decimal ExchangeRate { get; set; } = 1m;
    
    public string? CheckNumber { get; set; }
    public DateTime? CheckDate { get; set; }
    public string? CheckBankName { get; set; }
    public bool PostEntry { get; set; }

    public List<UpdateVoucherLineCommand> Lines { get; set; } = new();
    public List<VoucherAllocationInput> Allocations { get; set; } = new();
}

public class UpdateVoucherCommandHandler : IRequestHandler<UpdateVoucherCommand, bool>
{
    private readonly IERPDbContext _context;
    private readonly ICurrentUserService? _currentUserService;

    public UpdateVoucherCommandHandler(IERPDbContext context, ICurrentUserService? currentUserService = null)
    {
        _context = context;
        _currentUserService = currentUserService;
    }

    public async Task<bool> Handle(UpdateVoucherCommand request, CancellationToken cancellationToken)
    {
        var voucher = await _context.Vouchers
            .Include(v => v.Lines)
            .Include(v => v.Allocations)
            .Include(v => v.JournalEntry)
                .ThenInclude(je => je!.Lines)
            .FirstOrDefaultAsync(v => v.Id == request.Id, cancellationToken);

        if (voucher == null)
            throw new Exception("السند غير موجود");

        if (voucher.CheckClearingJournalEntryId.HasValue)
            throw new Exception("لا يمكن تعديل سند شيك تم تحصيله أو ارتداده بالفعل.");

        var settings = await _context.AccountingSettings.AsNoTracking().FirstOrDefaultAsync(cancellationToken);
        bool allowEdit = settings?.AllowEditPostedEntries ?? false;

        if (voucher.JournalEntry?.Status == JournalEntryStatus.Posted && !allowEdit)
            throw new Exception("لا يمكن تعديل السند لأن القيد المحاسبي المرتبط به مرحّل. الرجاء إلغاء ترحيل القيد أولاً أو تفعيل خيار تعديل القيود المرحلة من الإعدادات.");

        if (string.IsNullOrWhiteSpace(request.Description))
            throw new Exception("البيان العام للسند مطلوب.");

        var lineInputs = request.Lines
            .Select(l => new VoucherLineInput(l.AccountId, l.CustomerId, l.VendorId, l.CostCenterId, l.Amount, l.Description))
            .ToList();

        var (effectiveJeAccountId, checkStatus) = await VoucherValidationHelper.ValidateVoucherAndResolveAccountAsync(
            _context,
            _currentUserService,
            voucher.VoucherType,
            request.PaymentMethod,
            request.AccountId,
            request.SafeId,
            request.BankId,
            request.CheckNumber,
            request.CheckDate,
            request.CheckBankName,
            request.TotalAmount,
            lineInputs,
            cancellationToken);

        int voucherAccountId = request.AccountId;
        if (request.PaymentMethod == PaymentMethod.Safe && request.SafeId.HasValue)
            voucherAccountId = (await _context.Safes.AsNoTracking().FirstAsync(s => s.Id == request.SafeId.Value, cancellationToken)).AccountId;
        else if ((request.PaymentMethod == PaymentMethod.Bank || request.PaymentMethod == PaymentMethod.Check) && request.BankId.HasValue)
            voucherAccountId = (await _context.Banks.AsNoTracking().FirstAsync(b => b.Id == request.BankId.Value, cancellationToken)).AccountId;

        var activeFiscalPeriod = await AccountingTreeHelper.GetOpenFiscalPeriodAsync(_context, request.VoucherDate, cancellationToken);

        var baseCurr = await _context.Currencies.AsNoTracking().FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken)
            ?? throw new Exception("لا توجد عملة أساسية في النظام.");

        int effectiveCurrencyId = baseCurr.Id;
        decimal effectiveExchangeRate = 1m;
        if (request.CurrencyId.HasValue && request.CurrencyId.Value != baseCurr.Id)
        {
            var selectedCurrency = await _context.Currencies.AsNoTracking().FirstOrDefaultAsync(c => c.Id == request.CurrencyId.Value && c.IsActive, cancellationToken)
                ?? throw new Exception("العملة المحددة غير موجودة أو غير نشطة.");
            effectiveCurrencyId = selectedCurrency.Id;
            effectiveExchangeRate = request.ExchangeRate > 0 ? request.ExchangeRate : selectedCurrency.ExchangeRate;
            if (effectiveExchangeRate <= 0)
                throw new Exception("سعر الصرف يجب أن يكون أكبر من صفر.");
        }

        bool wasPosted = voucher.JournalEntry?.Status == JournalEntryStatus.Posted;
        if (wasPosted && voucher.JournalEntry != null)
        {
            await PartyBalanceService.ApplyJournalEntryToPartiesAsync(_context, voucher.JournalEntry, isReversal: true, "Voucher-Edit", cancellationToken);
            await VoucherAllocationHelper.ApplyAllocationsListAsync(_context, voucher.Allocations, isReversal: true, cancellationToken);
        }

        // 1. Update Voucher
        voucher.VoucherDate = request.VoucherDate;
        voucher.TotalAmount = request.TotalAmount;
        voucher.Description = request.Description.Trim();
        voucher.Reference = request.Reference?.Trim() ?? string.Empty;
        voucher.PaymentMethod = request.PaymentMethod;
        voucher.AccountId = voucherAccountId;
        voucher.SafeId = request.PaymentMethod == PaymentMethod.Safe ? request.SafeId : null;
        voucher.BankId = (request.PaymentMethod == PaymentMethod.Bank || request.PaymentMethod == PaymentMethod.Check) ? request.BankId : null;
        voucher.CurrencyId = effectiveCurrencyId;
        voucher.ExchangeRate = effectiveExchangeRate;
        voucher.CheckNumber = request.PaymentMethod == PaymentMethod.Check ? request.CheckNumber : null;
        voucher.CheckDate = request.PaymentMethod == PaymentMethod.Check ? request.CheckDate : null;
        voucher.CheckBankName = request.PaymentMethod == PaymentMethod.Check ? request.CheckBankName : null;
        voucher.CheckStatus = checkStatus;
        voucher.UpdatedAt = DateTime.UtcNow;

        _context.VoucherLines.RemoveRange(voucher.Lines);
        voucher.Lines = request.Lines.Select(l => new VoucherLine
        {
            AccountId = l.AccountId,
            CustomerId = l.CustomerId,
            VendorId = l.VendorId,
            CostCenterId = l.CostCenterId,
            Amount = l.Amount,
            Description = string.IsNullOrWhiteSpace(l.Description) ? request.Description.Trim() : l.Description.Trim(),
            UpdatedAt = DateTime.UtcNow
        }).ToList();

        // 2. Recreate or update Journal Entry
        if (voucher.JournalEntry == null)
        {
            voucher.JournalEntry = new JournalEntry
            {
                EntryNumber = await AccountingTreeHelper.GetNextJournalEntryNumberAsync(_context, cancellationToken),
                CurrencyId = effectiveCurrencyId,
                ExchangeRate = effectiveExchangeRate,
                CreatedAt = DateTime.UtcNow,
                Lines = new List<JournalEntryLine>()
            };
            _context.JournalEntries.Add(voucher.JournalEntry);
        }
        else
        {
            _context.JournalEntryLines.RemoveRange(voucher.JournalEntry.Lines);
            voucher.JournalEntry.Lines.Clear();
            voucher.JournalEntry.CurrencyId = effectiveCurrencyId;
            voucher.JournalEntry.ExchangeRate = effectiveExchangeRate;
        }

        voucher.JournalEntry.EntryDate = request.VoucherDate;
        voucher.JournalEntry.Description = request.Description.Trim();
        voucher.JournalEntry.Reference = string.IsNullOrWhiteSpace(request.Reference) ? voucher.VoucherNumber : request.Reference.Trim();
        voucher.JournalEntry.FiscalPeriodId = activeFiscalPeriod.Id;
        voucher.JournalEntry.UpdatedAt = DateTime.UtcNow;

        if (request.PostEntry)
        {
            voucher.JournalEntry.Status = JournalEntryStatus.Posted;
            voucher.JournalEntry.PostedAt = DateTime.UtcNow;
            voucher.JournalEntry.PostedBy = _currentUserService?.Username ?? "System";
        }
        else
        {
            voucher.JournalEntry.Status = JournalEntryStatus.Draft;
            voucher.JournalEntry.PostedAt = null;
            voucher.JournalEntry.PostedBy = null;
        }

        decimal baseTotalAmount = Math.Round(request.TotalAmount * effectiveExchangeRate, 4, MidpointRounding.AwayFromZero);

        var lineCustomerIds = request.Lines.Where(l => l.CustomerId.HasValue).Select(l => l.CustomerId!.Value).Distinct().ToList();
        var lineVendorIds = request.Lines.Where(l => l.VendorId.HasValue).Select(l => l.VendorId!.Value).Distinct().ToList();
        var newAllocations = await VoucherAllocationHelper.ValidateAndBuildAllocationsAsync(
            _context,
            voucher.VoucherType,
            baseTotalAmount,
            request.VoucherDate,
            request.Allocations,
            lineCustomerIds,
            lineVendorIds,
            cancellationToken);
        _context.VoucherAllocations.RemoveRange(voucher.Allocations);
        voucher.Allocations = newAllocations;
        decimal runningBaseLinesTotal = 0m;
        int lineOrder = 1;
        if (voucher.VoucherType == VoucherType.Receipt)
        {
            voucher.JournalEntry.Lines.Add(new JournalEntryLine
            {
                AccountId = effectiveJeAccountId,
                DebitAmount = request.TotalAmount,
                CreditAmount = 0,
                BaseDebitAmount = baseTotalAmount,
                BaseCreditAmount = 0,
                Description = request.Description.Trim(),
                LineOrder = lineOrder++
            });

            for (int i = 0; i < request.Lines.Count; i++)
            {
                var line = request.Lines[i];
                decimal baseLineAmount = (i == request.Lines.Count - 1)
                    ? baseTotalAmount - runningBaseLinesTotal
                    : Math.Round(line.Amount * effectiveExchangeRate, 4, MidpointRounding.AwayFromZero);
                runningBaseLinesTotal += baseLineAmount;

                voucher.JournalEntry.Lines.Add(new JournalEntryLine
                {
                    AccountId = line.AccountId,
                    DebitAmount = 0,
                    CreditAmount = line.Amount,
                    BaseDebitAmount = 0,
                    BaseCreditAmount = baseLineAmount,
                    Description = string.IsNullOrWhiteSpace(line.Description) ? request.Description.Trim() : line.Description.Trim(),
                    CostCenterId = line.CostCenterId,
                    CustomerId = line.CustomerId,
                    VendorId = line.VendorId,
                    LineOrder = lineOrder++
                });
            }
        }
        else
        {
            voucher.JournalEntry.Lines.Add(new JournalEntryLine
            {
                AccountId = effectiveJeAccountId,
                DebitAmount = 0,
                CreditAmount = request.TotalAmount,
                BaseDebitAmount = 0,
                BaseCreditAmount = baseTotalAmount,
                Description = request.Description.Trim(),
                LineOrder = lineOrder++
            });

            for (int i = 0; i < request.Lines.Count; i++)
            {
                var line = request.Lines[i];
                decimal baseLineAmount = (i == request.Lines.Count - 1)
                    ? baseTotalAmount - runningBaseLinesTotal
                    : Math.Round(line.Amount * effectiveExchangeRate, 4, MidpointRounding.AwayFromZero);
                runningBaseLinesTotal += baseLineAmount;

                voucher.JournalEntry.Lines.Add(new JournalEntryLine
                {
                    AccountId = line.AccountId,
                    DebitAmount = line.Amount,
                    CreditAmount = 0,
                    BaseDebitAmount = baseLineAmount,
                    BaseCreditAmount = 0,
                    Description = string.IsNullOrWhiteSpace(line.Description) ? request.Description.Trim() : line.Description.Trim(),
                    CostCenterId = line.CostCenterId,
                    CustomerId = line.CustomerId,
                    VendorId = line.VendorId,
                    LineOrder = lineOrder++
                });
            }
        }

        if (request.PostEntry)
        {
            await PartyBalanceService.ApplyJournalEntryToPartiesAsync(_context, voucher.JournalEntry, isReversal: false, "Voucher", cancellationToken);
            await VoucherAllocationHelper.ApplyAllocationsListAsync(_context, voucher.Allocations, isReversal: false, cancellationToken);
        }

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}

// === DELETE VOUCHER COMMAND ===
public class DeleteVoucherCommand : IRequest<bool>
{
    public int Id { get; set; }
}

public class DeleteVoucherCommandHandler : IRequestHandler<DeleteVoucherCommand, bool>
{
    private readonly IERPDbContext _context;

    public DeleteVoucherCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(DeleteVoucherCommand request, CancellationToken cancellationToken)
    {
        var voucher = await _context.Vouchers
            .Include(v => v.Lines)
            .Include(v => v.Allocations)
            .Include(v => v.JournalEntry)
                .ThenInclude(je => je!.Lines)
            .FirstOrDefaultAsync(v => v.Id == request.Id, cancellationToken);

        if (voucher == null)
            throw new Exception("السند غير موجود");

        if (voucher.CheckClearingJournalEntryId.HasValue)
            throw new Exception("لا يمكن حذف سند شيك مرتبط بقيد تحصيل أو ارتداد.");

        var settings = await _context.AccountingSettings.AsNoTracking().FirstOrDefaultAsync(cancellationToken);
        bool allowEdit = settings?.AllowEditPostedEntries ?? false;

        if (voucher.JournalEntry?.Status == JournalEntryStatus.Posted && !allowEdit)
            throw new Exception("لا يمكن حذف السند لأن القيد المحاسبي المرتبط به مرحّل. الرجاء إلغاء ترحيل القيد أولاً أو تفعيل خيار تعديل القيود المرحلة من الإعدادات.");

        if (voucher.JournalEntry != null)
        {
            var fiscalPeriod = await _context.FiscalPeriods
                .Include(p => p.FiscalYear)
                .FirstOrDefaultAsync(p => p.Id == voucher.JournalEntry.FiscalPeriodId, cancellationToken);
            if (fiscalPeriod != null && (fiscalPeriod.IsClosed || fiscalPeriod.FiscalYear.IsClosed))
                throw new Exception("لا يمكن حذف السند في فترة مالية أو سنة مالية مغلقة.");

            if (voucher.JournalEntry.Status == JournalEntryStatus.Posted)
            {
                await PartyBalanceService.ApplyJournalEntryToPartiesAsync(_context, voucher.JournalEntry, isReversal: true, "Voucher-Delete", cancellationToken);
                await VoucherAllocationHelper.ApplyAllocationsListAsync(_context, voucher.Allocations, isReversal: true, cancellationToken);
            }

            _context.JournalEntryLines.RemoveRange(voucher.JournalEntry.Lines);
            _context.JournalEntries.Remove(voucher.JournalEntry);
        }

        var voucherAttachments = _context.AccountingAttachments.Where(a => a.VoucherId == voucher.Id);
        _context.AccountingAttachments.RemoveRange(voucherAttachments);
        _context.VoucherAllocations.RemoveRange(voucher.Allocations);
        _context.VoucherLines.RemoveRange(voucher.Lines);
        _context.Vouchers.Remove(voucher);

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
