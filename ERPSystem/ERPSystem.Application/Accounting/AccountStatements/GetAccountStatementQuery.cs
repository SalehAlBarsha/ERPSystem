using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.AccountStatements;

public class GetAccountStatementQuery : IRequest<AccountStatementResult>
{
    public int AccountId { get; set; }
    public DateTime FromDate { get; set; }
    public DateTime ToDate { get; set; }
}

public class AccountStatementResult
{
    public int AccountId { get; set; }
    public string AccountCode { get; set; } = string.Empty;
    public string AccountNameAr { get; set; } = string.Empty;
    public int AccountNature { get; set; } // 1=Debit, 2=Credit
    public decimal OpeningBalance { get; set; }
    public decimal TotalDebit { get; set; }
    public decimal TotalCredit { get; set; }
    public decimal ClosingBalance { get; set; }
    public List<AccountStatementLine> Lines { get; set; } = new();
}

public class AccountStatementLine
{
    public DateTime Date { get; set; }
    public string EntryNumber { get; set; } = string.Empty;
    public int EntryId { get; set; }
    public string Description { get; set; } = string.Empty;
    public decimal Debit { get; set; }
    public decimal Credit { get; set; }
    public decimal RunningBalance { get; set; }
    public string? CostCenterName { get; set; }
    public string? CurrencyName { get; set; }
    public decimal ExchangeRate { get; set; }
    public string? CustomerName { get; set; }
    public string? VendorName { get; set; }
}

public class GetAccountStatementQueryHandler : IRequestHandler<GetAccountStatementQuery, AccountStatementResult>
{
    private readonly IERPDbContext _context;
    public GetAccountStatementQueryHandler(IERPDbContext context) => _context = context;

    public async Task<AccountStatementResult> Handle(GetAccountStatementQuery request, CancellationToken cancellationToken)
    {
        var account = await _context.Accounts.FindAsync(new object[] { request.AccountId }, cancellationToken);
        if (account == null) throw new Exception("الحساب غير موجود.");

        // Determine balance sign based on account nature
        // Debit nature: balance = Debit - Credit (positive = debit balance)
        // Credit nature: balance = Credit - Debit (positive = credit balance)
        bool isDebitNature = account.AccountNature == AccountNature.Debit;

        // Get opening balance: account's initial opening balance + sum of all posted entries BEFORE fromDate
        var openingLines = await _context.JournalEntryLines
            .Include(l => l.JournalEntry)
            .Where(l => l.AccountId == request.AccountId
                     && l.JournalEntry.Status == JournalEntryStatus.Posted
                     && l.JournalEntry.EntryDate < request.FromDate)
            .ToListAsync(cancellationToken);

        var openingDebit = openingLines.Sum(l => l.DebitAmount);
        var openingCredit = openingLines.Sum(l => l.CreditAmount);
        // Include account's OpeningBalance + movements before period
        decimal openingBalance = account.OpeningBalance + (openingDebit - openingCredit);

        // Get period entries
        var periodLines = await _context.JournalEntryLines
            .Include(l => l.JournalEntry)
                .ThenInclude(j => j.Currency)
            .Include(l => l.CostCenter)
            .Include(l => l.Customer)
            .Include(l => l.Vendor)
            .Where(l => l.AccountId == request.AccountId
                     && l.JournalEntry.Status == JournalEntryStatus.Posted
                     && l.JournalEntry.EntryDate >= request.FromDate
                     && l.JournalEntry.EntryDate <= request.ToDate)
            .OrderBy(l => l.JournalEntry.EntryDate)
            .ThenBy(l => l.JournalEntry.EntryNumber)
            .ToListAsync(cancellationToken);

        decimal runningBalance = openingBalance;
        var resultLines = new List<AccountStatementLine>();

        foreach (var line in periodLines)
        {
            runningBalance += line.DebitAmount - line.CreditAmount;

            resultLines.Add(new AccountStatementLine
            {
                Date = line.JournalEntry.EntryDate,
                EntryNumber = line.JournalEntry.EntryNumber,
                EntryId = line.JournalEntry.Id,
                Description = line.Description ?? line.JournalEntry.Description,
                Debit = line.DebitAmount,
                Credit = line.CreditAmount,
                RunningBalance = runningBalance,
                CostCenterName = line.CostCenter?.NameAr,
                CurrencyName = line.JournalEntry.Currency?.Code,
                ExchangeRate = line.JournalEntry.ExchangeRate,
                CustomerName = line.Customer?.NameAr,
                VendorName = line.Vendor?.NameAr
            });
        }

        return new AccountStatementResult
        {
            AccountId = account.Id,
            AccountCode = account.AccountCode,
            AccountNameAr = account.AccountNameAr,
            AccountNature = (int)account.AccountNature,
            OpeningBalance = openingBalance,
            TotalDebit = periodLines.Sum(l => l.DebitAmount),
            TotalCredit = periodLines.Sum(l => l.CreditAmount),
            ClosingBalance = runningBalance,
            Lines = resultLines
        };
    }
}
