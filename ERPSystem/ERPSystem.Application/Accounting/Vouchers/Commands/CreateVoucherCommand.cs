using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.Vouchers.Commands;

public class CreateVoucherCommand : IRequest<int>
{
    public VoucherType VoucherType { get; set; }
    public DateTime VoucherDate { get; set; }
    public decimal Amount { get; set; }
    public int AccountId { get; set; } 
    public int RelatedAccountId { get; set; } 
    public int? CostCenterId { get; set; }
    public string Description { get; set; } = string.Empty;
    public string Reference { get; set; } = string.Empty;
}

public class CreateVoucherCommandHandler : IRequestHandler<CreateVoucherCommand, int>
{
    private readonly IERPDbContext _context;

    public CreateVoucherCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<int> Handle(CreateVoucherCommand request, CancellationToken cancellationToken)
    {
        // 1. Determine Voucher Number
        var prefix = request.VoucherType == VoucherType.Receipt ? "RV-" : "PV-";
        var count = await _context.Vouchers.CountAsync(v => v.VoucherType == request.VoucherType, cancellationToken);
        var voucherNumber = $"{prefix}{DateTime.Now:yyyyMMdd}-{(count + 1):D4}";

        // 2. Create Journal Entry
        var baseCurrency = await _context.Currencies.FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken);
        var currencyId = baseCurrency?.Id ?? 1;
        
        var journalEntry = new JournalEntry
        {
            EntryNumber = $"JE-{DateTime.Now:yyyyMMdd}-{(await _context.JournalEntries.CountAsync(cancellationToken) + 1):D4}",
            EntryDate = request.VoucherDate,
            Description = request.Description,
            Status = JournalEntryStatus.Draft,
            CreatedAt = DateTime.UtcNow,
            CurrencyId = currencyId,
            FiscalPeriodId = 1, // Defaulting for now
            ExchangeRate = 1,
            Lines = new List<JournalEntryLine>()
        };

        // 3. Create Journal Entry Lines
        if (request.VoucherType == VoucherType.Receipt)
        {
            // Receipt: Debit Cash, Credit Related
            journalEntry.Lines.Add(new JournalEntryLine { AccountId = request.AccountId, DebitAmount = request.Amount, CreditAmount = 0, BaseDebitAmount = request.Amount, BaseCreditAmount = 0, Description = request.Description, LineOrder = 1 });
            journalEntry.Lines.Add(new JournalEntryLine { AccountId = request.RelatedAccountId, DebitAmount = 0, CreditAmount = request.Amount, BaseDebitAmount = 0, BaseCreditAmount = request.Amount, Description = request.Description, CostCenterId = request.CostCenterId, LineOrder = 2 });
        }
        else
        {
            // Payment: Debit Related, Credit Cash
            journalEntry.Lines.Add(new JournalEntryLine { AccountId = request.RelatedAccountId, DebitAmount = request.Amount, CreditAmount = 0, BaseDebitAmount = request.Amount, BaseCreditAmount = 0, Description = request.Description, CostCenterId = request.CostCenterId, LineOrder = 1 });
            journalEntry.Lines.Add(new JournalEntryLine { AccountId = request.AccountId, DebitAmount = 0, CreditAmount = request.Amount, BaseDebitAmount = 0, BaseCreditAmount = request.Amount, Description = request.Description, LineOrder = 2 });
        }

        // 4. Create Voucher
        var voucher = new Voucher
        {
            VoucherNumber = voucherNumber,
            VoucherType = request.VoucherType,
            VoucherDate = request.VoucherDate,
            Amount = request.Amount,
            AccountId = request.AccountId,
            RelatedAccountId = request.RelatedAccountId,
            CostCenterId = request.CostCenterId,
            Description = request.Description,
            Reference = request.Reference,
            JournalEntry = journalEntry,
            CreatedAt = DateTime.UtcNow
        };

        _context.Vouchers.Add(voucher);
        await _context.SaveChangesAsync(cancellationToken);

        return voucher.Id;
    }
}
