using ERPSystem.Application.Accounting.Services;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.JournalEntries.Commands;

public class CreateJournalEntryCommand : IRequest<int>
{
    public DateTime EntryDate { get; set; } = DateTime.Today;
    public string Description { get; set; } = string.Empty;
    public string? Reference { get; set; }
    public int CurrencyId { get; set; }
    public decimal ExchangeRate { get; set; } = 1m;
    public List<JournalEntryLineInput> Lines { get; set; } = new();
}

public class JournalEntryLineInput
{
    public int AccountId { get; set; }
    public decimal DebitAmount { get; set; }
    public decimal CreditAmount { get; set; }
    public string? Description { get; set; }
    public int? CostCenterId { get; set; }
    public int? CustomerId { get; set; }
    public int? VendorId { get; set; }
}

public class CreateJournalEntryCommandHandler : IRequestHandler<CreateJournalEntryCommand, int>
{
    private readonly IERPDbContext _context;

    public CreateJournalEntryCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<int> Handle(CreateJournalEntryCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Description))
            throw new Exception("البيان العام للقيد مطلوب.");

        await JournalEntryValidationHelper.ValidateLinesAsync(_context, request.Lines, cancellationToken);

        var fiscalPeriod = await AccountingTreeHelper.GetOpenFiscalPeriodAsync(_context, request.EntryDate, cancellationToken);
        var (currencyId, exchangeRate, fractionDigits) =
            await JournalEntryValidationHelper.ValidateAndBuildCurrencyAsync(_context, request.CurrencyId, request.ExchangeRate, cancellationToken);
        var entryNumber = await AccountingTreeHelper.GetNextJournalEntryNumberAsync(_context, cancellationToken);

        var entry = new JournalEntry
        {
            EntryNumber = entryNumber,
            EntryDate = request.EntryDate,
            Description = request.Description.Trim(),
            Reference = request.Reference,
            Status = JournalEntryStatus.Draft,
            FiscalPeriodId = fiscalPeriod.Id,
            CurrencyId = currencyId,
            ExchangeRate = exchangeRate,
            CreatedAt = DateTime.UtcNow,
            Lines = JournalEntryValidationHelper.BuildBalancedLines(request.Lines, exchangeRate, fractionDigits)
        };

        _context.JournalEntries.Add(entry);
        await _context.SaveChangesAsync(cancellationToken);

        return entry.Id;
    }
}
