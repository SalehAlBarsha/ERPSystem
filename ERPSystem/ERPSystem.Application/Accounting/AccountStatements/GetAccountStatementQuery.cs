using ERPSystem.Application.Accounting.Services;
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
    public int? CostCenterId { get; set; }
    public int? CustomerId { get; set; }
    public int? VendorId { get; set; }
    public string? CurrentUserId { get; set; }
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
    public string AccountCode { get; set; } = string.Empty;
    public string AccountNameAr { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public decimal Debit { get; set; }
    public decimal Credit { get; set; }
    public decimal RunningBalance { get; set; }
    public string? CostCenterName { get; set; }
    public string? CurrencyName { get; set; }
    public decimal ExchangeRate { get; set; }
    public string? CustomerName { get; set; }
    public string? VendorName { get; set; }
    public string Source { get; set; } = string.Empty;
}

public class GetAccountStatementQueryHandler : IRequestHandler<GetAccountStatementQuery, AccountStatementResult>
{
    private readonly IERPDbContext _context;
    public GetAccountStatementQueryHandler(IERPDbContext context) => _context = context;

    public async Task<AccountStatementResult> Handle(GetAccountStatementQuery request, CancellationToken cancellationToken)
    {
        var allAccounts = await _context.Accounts.AsNoTracking().ToListAsync(cancellationToken);
        var account = allAccounts.FirstOrDefault(a => a.Id == request.AccountId)
            ?? throw new Exception("الحساب غير موجود.");

        var allowedIds = await AccountingTreeHelper.GetAllowedAccountIdsAsync(_context, request.CurrentUserId, cancellationToken);

        List<int> targetAccountIds;
        if (account.IsSummary)
        {
            var leafMap = AccountingTreeHelper.BuildLeafDescendantsMap(allAccounts);
            targetAccountIds = leafMap.TryGetValue(account.Id, out var desc) ? desc : new List<int>();
            if (allowedIds != null)
                targetAccountIds = targetAccountIds.Where(id => allowedIds.Contains(id)).ToList();

            if (!targetAccountIds.Any() && allowedIds != null)
                throw new UnauthorizedAccessException("غير مصرح لك بالوصول لكشف حساب هذا الحساب.");
        }
        else
        {
            if (allowedIds != null && !allowedIds.Contains(request.AccountId))
                throw new UnauthorizedAccessException("غير مصرح لك بالوصول لكشف حساب هذا الحساب.");

            targetAccountIds = new List<int> { request.AccountId };
        }

        var fromDate = request.FromDate.Date;
        var toDateExclusive = AccountingTreeHelper.EndOfDayExclusive(request.ToDate);

        List<int>? costCenterIds = request.CostCenterId.HasValue
            ? await AccountingTreeHelper.GetCostCenterAndDescendantsAsync(_context, request.CostCenterId.Value, cancellationToken)
            : null;

        // Compute Opening Balance (unless filtered to specific customer/vendor subledger where global account OB doesn't apply)
        decimal openingBalance = 0m;
        if (!request.CustomerId.HasValue && !request.VendorId.HasValue)
        {
            var targetAccounts = allAccounts.Where(a => targetAccountIds.Contains(a.Id)).ToList();
            var obMap = await AccountingTreeHelper.GetOpeningBalancesByAccountAsync(
                _context, targetAccounts, fromDate, costCenterIds, cancellationToken);
            foreach (var kv in obMap)
                openingBalance += kv.Value.Debit - kv.Value.Credit;
        }

        var baselineStart = await AccountingTreeHelper.GetOpeningBaselineStartDateAsync(_context, fromDate, cancellationToken);
        var excludedOpeningJeIds = await AccountingTreeHelper.GetExcludedOpeningJournalEntryIdsAsync(_context, cancellationToken);

        var baseLinesQuery = _context.JournalEntryLines
            .AsNoTracking()
            .Where(l => targetAccountIds.Contains(l.AccountId) && l.JournalEntry.Status == JournalEntryStatus.Posted);

        if (excludedOpeningJeIds.Any())
            baseLinesQuery = baseLinesQuery.Where(l => !excludedOpeningJeIds.Contains(l.JournalEntryId));

        if (costCenterIds != null)
            baseLinesQuery = baseLinesQuery.Where(l => l.CostCenterId.HasValue && costCenterIds.Contains(l.CostCenterId.Value));

        if (request.CustomerId.HasValue)
            baseLinesQuery = baseLinesQuery.Where(l => l.CustomerId == request.CustomerId.Value);

        if (request.VendorId.HasValue)
            baseLinesQuery = baseLinesQuery.Where(l => l.VendorId == request.VendorId.Value);

        var priorQuery = baseLinesQuery.Where(l => l.JournalEntry.EntryDate < fromDate);
        if (baselineStart.HasValue)
            priorQuery = priorQuery.Where(l => l.JournalEntry.EntryDate >= baselineStart.Value);

        var priorDiff = await priorQuery
            .Select(l => (l.BaseDebitAmount != 0 ? l.BaseDebitAmount : l.DebitAmount) -
                         (l.BaseCreditAmount != 0 ? l.BaseCreditAmount : l.CreditAmount))
            .SumAsync(cancellationToken);

        openingBalance += priorDiff;

        var periodLines = await baseLinesQuery
            .Where(l => l.JournalEntry.EntryDate >= fromDate && l.JournalEntry.EntryDate < toDateExclusive)
            .OrderBy(l => l.JournalEntry.EntryDate)
            .ThenBy(l => l.JournalEntry.EntryNumber)
            .ThenBy(l => l.LineOrder)
            .Select(l => new
            {
                EntryDate = l.JournalEntry.EntryDate,
                EntryNumber = l.JournalEntry.EntryNumber,
                EntryId = l.JournalEntryId,
                EntryDescription = l.JournalEntry.Description,
                CurrencyCode = l.JournalEntry.Currency != null ? l.JournalEntry.Currency.Code : null,
                ExchangeRate = l.JournalEntry.ExchangeRate,
                AccountCode = l.Account.AccountCode,
                AccountNameAr = l.Account.AccountNameAr,
                LineDescription = l.Description,
                l.DebitAmount,
                l.CreditAmount,
                l.BaseDebitAmount,
                l.BaseCreditAmount,
                CostCenterName = l.CostCenter != null ? l.CostCenter.NameAr : null,
                CustomerName = l.Customer != null ? l.Customer.NameAr : null,
                VendorName = l.Vendor != null ? l.Vendor.NameAr : null
            })
            .ToListAsync(cancellationToken);

        var sourceLookup = await AccountingTreeHelper.BuildEntrySourceLookupAsync(
            _context, periodLines.Select(l => l.EntryId), cancellationToken);

        decimal runningBalance = openingBalance;
        decimal totalDebit = 0m;
        decimal totalCredit = 0m;
        var resultLines = new List<AccountStatementLine>(periodLines.Count);

        foreach (var line in periodLines)
        {
            decimal debit = line.BaseDebitAmount != 0 ? line.BaseDebitAmount : line.DebitAmount;
            decimal credit = line.BaseCreditAmount != 0 ? line.BaseCreditAmount : line.CreditAmount;
            totalDebit += debit;
            totalCredit += credit;
            runningBalance += debit - credit;

            string source = sourceLookup.TryGetValue(line.EntryId, out var src)
                ? src
                : $"قيد يومية ({line.EntryNumber})";

            resultLines.Add(new AccountStatementLine
            {
                Date = line.EntryDate,
                EntryNumber = line.EntryNumber,
                EntryId = line.EntryId,
                AccountCode = line.AccountCode,
                AccountNameAr = line.AccountNameAr,
                Description = string.IsNullOrWhiteSpace(line.LineDescription) ? line.EntryDescription : line.LineDescription,
                Debit = debit,
                Credit = credit,
                RunningBalance = runningBalance,
                CostCenterName = line.CostCenterName,
                CurrencyName = line.CurrencyCode,
                ExchangeRate = line.ExchangeRate,
                CustomerName = line.CustomerName,
                VendorName = line.VendorName,
                Source = source
            });
        }

        return new AccountStatementResult
        {
            AccountId = account.Id,
            AccountCode = account.AccountCode,
            AccountNameAr = account.AccountNameAr,
            AccountNature = (int)account.AccountNature,
            OpeningBalance = openingBalance,
            TotalDebit = totalDebit,
            TotalCredit = totalCredit,
            ClosingBalance = runningBalance,
            Lines = resultLines
        };
    }
}
