using ERPSystem.Application.Accounting.Services;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.Vouchers.Commands;

public class CreateVoucherLineCommand
{
    public int AccountId { get; set; }
    public int? CustomerId { get; set; }
    public int? VendorId { get; set; }
    public int? CostCenterId { get; set; }
    public decimal Amount { get; set; }
    public string Description { get; set; } = string.Empty;
}

public class CreateVoucherCommand : IRequest<int>
{
    public VoucherType VoucherType { get; set; }
    public DateTime VoucherDate { get; set; }
    public decimal TotalAmount { get; set; }
    public string Description { get; set; } = string.Empty;
    public string Reference { get; set; } = string.Empty;

    public PaymentMethod PaymentMethod { get; set; }
    public int AccountId { get; set; } // The header account (Safe, Bank, etc)
    public int? SafeId { get; set; }
    public int? BankId { get; set; }

    public string? CheckNumber { get; set; }
    public DateTime? CheckDate { get; set; }
    public string? CheckBankName { get; set; }
    public bool PostEntry { get; set; }

    public List<CreateVoucherLineCommand> Lines { get; set; } = new();
}

public class CreateVoucherCommandHandler : IRequestHandler<CreateVoucherCommand, int>
{
    private readonly IERPDbContext _context;
    private readonly ICurrentUserService? _currentUserService;

    public CreateVoucherCommandHandler(IERPDbContext context, ICurrentUserService? currentUserService = null)
    {
        _context = context;
        _currentUserService = currentUserService;
    }

    public async Task<int> Handle(CreateVoucherCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Description))
            throw new Exception("البيان العام للسند مطلوب.");

        var lineInputs = request.Lines
            .Select(l => new VoucherLineInput(l.AccountId, l.CustomerId, l.VendorId, l.CostCenterId, l.Amount, l.Description))
            .ToList();

        var (effectiveJeAccountId, checkStatus) = await VoucherValidationHelper.ValidateVoucherAndResolveAccountAsync(
            _context,
            _currentUserService,
            request.VoucherType,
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

        var baseCurrency = await _context.Currencies.AsNoTracking().FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken)
            ?? throw new Exception("لا توجد عملة أساسية معرفة في النظام. يرجى تعريف العملة الأساسية أولاً.");

        // 1. Determine Voucher Number
        var prefix = request.VoucherType == VoucherType.Receipt ? "RV-" : "PV-";
        var dayPrefix = $"{prefix}{request.VoucherDate:yyyyMMdd}-";

        var maxVoucherNumber = await _context.Vouchers
            .AsNoTracking()
            .Where(v => v.VoucherType == request.VoucherType && v.VoucherNumber.StartsWith(dayPrefix))
            .OrderByDescending(v => v.VoucherNumber)
            .Select(v => v.VoucherNumber)
            .FirstOrDefaultAsync(cancellationToken);

        int nextVoucherSeq = 1;
        if (!string.IsNullOrEmpty(maxVoucherNumber))
        {
            var parts = maxVoucherNumber.Split('-');
            if (parts.Length > 0 && int.TryParse(parts[^1], out int parsed))
                nextVoucherSeq = parsed + 1;
        }
        var voucherNumber = $"{dayPrefix}{nextVoucherSeq:D4}";

        // 2. Create Journal Entry
        var entryNumber = await AccountingTreeHelper.GetNextJournalEntryNumberAsync(_context, cancellationToken);
        var cleanDesc = request.Description.Trim();
        var cleanRef = string.IsNullOrWhiteSpace(request.Reference) ? voucherNumber : request.Reference.Trim();

        var journalEntry = new JournalEntry
        {
            EntryNumber = entryNumber,
            EntryDate = request.VoucherDate,
            Description = cleanDesc,
            Reference = cleanRef,
            Status = request.PostEntry ? JournalEntryStatus.Posted : JournalEntryStatus.Draft,
            PostedAt = request.PostEntry ? DateTime.UtcNow : null,
            PostedBy = request.PostEntry ? (_currentUserService?.Username ?? "System") : null,
            CreatedAt = DateTime.UtcNow,
            CurrencyId = baseCurrency.Id,
            FiscalPeriodId = activeFiscalPeriod.Id,
            ExchangeRate = 1m,
            Lines = new List<JournalEntryLine>()
        };

        int lineOrder = 1;
        if (request.VoucherType == VoucherType.Receipt)
        {
            journalEntry.Lines.Add(new JournalEntryLine
            {
                AccountId = effectiveJeAccountId,
                DebitAmount = request.TotalAmount,
                CreditAmount = 0,
                BaseDebitAmount = request.TotalAmount,
                BaseCreditAmount = 0,
                Description = cleanDesc,
                LineOrder = lineOrder++
            });

            foreach (var line in request.Lines)
            {
                journalEntry.Lines.Add(new JournalEntryLine
                {
                    AccountId = line.AccountId,
                    DebitAmount = 0,
                    CreditAmount = line.Amount,
                    BaseDebitAmount = 0,
                    BaseCreditAmount = line.Amount,
                    Description = string.IsNullOrWhiteSpace(line.Description) ? cleanDesc : line.Description.Trim(),
                    CostCenterId = line.CostCenterId,
                    CustomerId = line.CustomerId,
                    VendorId = line.VendorId,
                    LineOrder = lineOrder++
                });
            }
        }
        else
        {
            journalEntry.Lines.Add(new JournalEntryLine
            {
                AccountId = effectiveJeAccountId,
                DebitAmount = 0,
                CreditAmount = request.TotalAmount,
                BaseDebitAmount = 0,
                BaseCreditAmount = request.TotalAmount,
                Description = cleanDesc,
                LineOrder = lineOrder++
            });

            foreach (var line in request.Lines)
            {
                journalEntry.Lines.Add(new JournalEntryLine
                {
                    AccountId = line.AccountId,
                    DebitAmount = line.Amount,
                    CreditAmount = 0,
                    BaseDebitAmount = line.Amount,
                    BaseCreditAmount = 0,
                    Description = string.IsNullOrWhiteSpace(line.Description) ? cleanDesc : line.Description.Trim(),
                    CostCenterId = line.CostCenterId,
                    CustomerId = line.CustomerId,
                    VendorId = line.VendorId,
                    LineOrder = lineOrder++
                });
            }
        }

        // 3. Create Voucher
        var voucher = new Voucher
        {
            VoucherNumber = voucherNumber,
            VoucherType = request.VoucherType,
            VoucherDate = request.VoucherDate,
            TotalAmount = request.TotalAmount,
            Description = cleanDesc,
            Reference = request.Reference?.Trim() ?? string.Empty,
            PaymentMethod = request.PaymentMethod,
            AccountId = voucherAccountId,
            SafeId = request.PaymentMethod == PaymentMethod.Safe ? request.SafeId : null,
            BankId = (request.PaymentMethod == PaymentMethod.Bank || request.PaymentMethod == PaymentMethod.Check) ? request.BankId : null,
            CheckNumber = request.PaymentMethod == PaymentMethod.Check ? request.CheckNumber?.Trim() : null,
            CheckDate = request.PaymentMethod == PaymentMethod.Check ? request.CheckDate : null,
            CheckBankName = request.PaymentMethod == PaymentMethod.Check ? request.CheckBankName?.Trim() : null,
            CheckStatus = checkStatus,
            JournalEntry = journalEntry,
            CreatedAt = DateTime.UtcNow,
            Lines = request.Lines.Select(l => new VoucherLine
            {
                AccountId = l.AccountId,
                CustomerId = l.CustomerId,
                VendorId = l.VendorId,
                CostCenterId = l.CostCenterId,
                Amount = l.Amount,
                Description = string.IsNullOrWhiteSpace(l.Description) ? cleanDesc : l.Description.Trim()
            }).ToList()
        };

        _context.Vouchers.Add(voucher);

        if (request.PostEntry)
        {
            await PartyBalanceService.ApplyJournalEntryToPartiesAsync(_context, journalEntry, isReversal: false, "Voucher", cancellationToken);
        }

        await _context.SaveChangesAsync(cancellationToken);

        return voucher.Id;
    }
}
