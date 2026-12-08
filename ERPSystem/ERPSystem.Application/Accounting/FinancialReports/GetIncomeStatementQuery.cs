using ERPSystem.Application.Accounting.Services;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.FinancialReports;

public class GetIncomeStatementQuery : IRequest<IncomeStatementResult>
{
    public DateTime FromDate { get; set; }
    public DateTime ToDate { get; set; }
    public int? CostCenterId { get; set; }
    public string? UserId { get; set; }
}

public class IncomeStatementResult
{
    public List<IncomeStatementSection> Sections { get; set; } = new();

    public decimal TotalOperatingRevenues { get; set; }
    public decimal TotalCOGS { get; set; }
    public decimal GrossProfit { get; set; }

    public decimal TotalAdminExpenses { get; set; }
    public decimal TotalSellingExpenses { get; set; }
    public decimal OperatingIncome { get; set; }

    public decimal TotalOtherRevenues { get; set; }
    public decimal TotalOtherExpenses { get; set; }
    public decimal NetIncome { get; set; }

    public bool IsConfigured { get; set; }
    public List<string> UnmappedActiveAccounts { get; set; } = new();
}

public class IncomeStatementSection
{
    public string TitleAr { get; set; } = string.Empty;
    public string TitleEn { get; set; } = string.Empty;
    public decimal Total { get; set; }
    public List<IncomeStatementItem> Items { get; set; } = new();
}

public class IncomeStatementItem
{
    public int AccountId { get; set; }
    public string AccountCode { get; set; } = string.Empty;
    public string AccountNameAr { get; set; } = string.Empty;
    public string AccountNameEn { get; set; } = string.Empty;
    public decimal Balance { get; set; }
}

public class GetIncomeStatementQueryHandler : IRequestHandler<GetIncomeStatementQuery, IncomeStatementResult>
{
    private readonly IERPDbContext _context;
    public GetIncomeStatementQueryHandler(IERPDbContext context) => _context = context;

    public async Task<IncomeStatementResult> Handle(GetIncomeStatementQuery request, CancellationToken cancellationToken)
    {
        var fromDate = request.FromDate.Date;
        var toDateExclusive = AccountingTreeHelper.EndOfDayExclusive(request.ToDate);

        var settings = await _context.AccountingSettings.AsNoTracking().FirstOrDefaultAsync(cancellationToken);

        bool isConfigured = settings != null && (
            !string.IsNullOrWhiteSpace(settings.IncomeStatementRevenueAccounts) ||
            !string.IsNullOrWhiteSpace(settings.IncomeStatementCOGSAccounts) ||
            !string.IsNullOrWhiteSpace(settings.IncomeStatementAdminExpensesAccounts) ||
            !string.IsNullOrWhiteSpace(settings.IncomeStatementSellingExpensesAccounts) ||
            !string.IsNullOrWhiteSpace(settings.IncomeStatementOtherRevenuesAccounts) ||
            !string.IsNullOrWhiteSpace(settings.IncomeStatementOtherExpensesAccounts));

        var accounts = await _context.Accounts.AsNoTracking().ToListAsync(cancellationToken);
        var accountsMap = accounts.ToDictionary(a => a.Id);
        var leafDescendantsMap = AccountingTreeHelper.BuildLeafDescendantsMap(accounts);
        var allowedIds = await AccountingTreeHelper.GetAllowedAccountIdsAsync(_context, request.UserId, cancellationToken);

        var entryQuery = _context.JournalEntryLines
            .AsNoTracking()
            .Where(l => l.JournalEntry.Status == JournalEntryStatus.Posted
                     && l.JournalEntry.EntryDate >= fromDate
                     && l.JournalEntry.EntryDate < toDateExclusive);

        if (request.CostCenterId.HasValue)
        {
            var costCenterIds = await AccountingTreeHelper.GetCostCenterAndDescendantsAsync(_context, request.CostCenterId.Value, cancellationToken);
            entryQuery = entryQuery.Where(l => l.CostCenterId.HasValue && costCenterIds.Contains(l.CostCenterId.Value));
        }

        var balanceLookup = await entryQuery
            .GroupBy(l => l.AccountId)
            .Select(g => new
            {
                AccountId = g.Key,
                TotalDebit = g.Sum(l => l.BaseDebitAmount != 0 ? l.BaseDebitAmount : l.DebitAmount),
                TotalCredit = g.Sum(l => l.BaseCreditAmount != 0 ? l.BaseCreditAmount : l.CreditAmount)
            })
            .ToDictionaryAsync(b => b.AccountId, b => (TotalDebit: b.TotalDebit, TotalCredit: b.TotalCredit), cancellationToken);

        var result = new IncomeStatementResult { IsConfigured = isConfigured };

        if (isConfigured && settings != null)
        {
            var mappedLeafIds = new HashSet<int>();
            var revenueIds = ParseIds(settings.IncomeStatementRevenueAccounts);
            var cogsIds = ParseIds(settings.IncomeStatementCOGSAccounts);
            var adminIds = ParseIds(settings.IncomeStatementAdminExpensesAccounts);
            var sellingIds = ParseIds(settings.IncomeStatementSellingExpensesAccounts);
            var otherRevIds = ParseIds(settings.IncomeStatementOtherRevenuesAccounts);
            var otherExpIds = ParseIds(settings.IncomeStatementOtherExpensesAccounts);

            var revenueSection = BuildSection("الإيرادات التشغيلية / المبيعات", "Operating Revenues / Sales", revenueIds, balanceLookup, accountsMap, leafDescendantsMap, allowedIds, true, mappedLeafIds);
            var cogsSection = BuildSection("تكلفة المبيعات", "Cost of Sales / COGS", cogsIds, balanceLookup, accountsMap, leafDescendantsMap, allowedIds, false, mappedLeafIds);
            var adminSection = BuildSection("المصاريف الإدارية والعمومية", "Administrative & General Expenses", adminIds, balanceLookup, accountsMap, leafDescendantsMap, allowedIds, false, mappedLeafIds);
            var sellingSection = BuildSection("المصاريف البيعية والتسويقية", "Selling & Distribution Expenses", sellingIds, balanceLookup, accountsMap, leafDescendantsMap, allowedIds, false, mappedLeafIds);
            var otherRevSection = BuildSection("إيرادات أخرى", "Other Revenues", otherRevIds, balanceLookup, accountsMap, leafDescendantsMap, allowedIds, true, mappedLeafIds);
            var otherExpSection = BuildSection("مصاريف أخرى", "Other Expenses", otherExpIds, balanceLookup, accountsMap, leafDescendantsMap, allowedIds, false, mappedLeafIds);

            result.TotalOperatingRevenues = revenueSection.Total;
            result.TotalCOGS = cogsSection.Total;
            result.GrossProfit = result.TotalOperatingRevenues - result.TotalCOGS;

            result.TotalAdminExpenses = adminSection.Total;
            result.TotalSellingExpenses = sellingSection.Total;
            result.OperatingIncome = result.GrossProfit - (result.TotalAdminExpenses + result.TotalSellingExpenses);

            result.TotalOtherRevenues = otherRevSection.Total;
            result.TotalOtherExpenses = otherExpSection.Total;
            result.NetIncome = result.OperatingIncome + result.TotalOtherRevenues - result.TotalOtherExpenses;

            result.Sections.AddRange(new[] { revenueSection, cogsSection, adminSection, sellingSection, otherRevSection, otherExpSection });

            // Detect active P&L accounts with period movements that are missing from mapping
            foreach (var acc in accounts.Where(a => (a.AccountType == AccountType.Revenue || a.AccountType == AccountType.Expense)
                && (!a.IsSummary || balanceLookup.ContainsKey(a.Id))))
            {
                if (allowedIds != null && !allowedIds.Contains(acc.Id)) continue;
                if (mappedLeafIds.Contains(acc.Id)) continue;
                if (balanceLookup.TryGetValue(acc.Id, out var bal) && (bal.TotalDebit != 0 || bal.TotalCredit != 0))
                {
                    result.UnmappedActiveAccounts.Add($"{acc.AccountCode} - {acc.AccountNameAr}");
                }
            }
        }
        else
        {
            var revenueIds = accounts.Where(a => a.AccountType == AccountType.Revenue && (!a.IsSummary || balanceLookup.ContainsKey(a.Id))).Select(a => a.Id).ToList();
            var expenseIds = accounts.Where(a => a.AccountType == AccountType.Expense && (!a.IsSummary || balanceLookup.ContainsKey(a.Id))).Select(a => a.Id).ToList();

            var revenueSection = BuildSection("إجمالي الإيرادات", "Total Revenues", revenueIds, balanceLookup, accountsMap, leafDescendantsMap, allowedIds, true, null);
            var expenseSection = BuildSection("إجمالي المصروفات", "Total Expenses", expenseIds, balanceLookup, accountsMap, leafDescendantsMap, allowedIds, false, null);

            result.TotalOperatingRevenues = revenueSection.Total;
            result.GrossProfit = revenueSection.Total;
            result.TotalAdminExpenses = expenseSection.Total;
            result.OperatingIncome = result.GrossProfit - expenseSection.Total;
            result.NetIncome = result.OperatingIncome;

            result.Sections.Add(revenueSection);
            result.Sections.Add(expenseSection);
        }

        return result;
    }

    private static List<int> ParseIds(string? commaSeparated)
    {
        if (string.IsNullOrWhiteSpace(commaSeparated)) return new();
        return commaSeparated.Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(s => int.TryParse(s.Trim(), out var id) ? id : 0)
            .Where(id => id > 0)
            .Distinct()
            .ToList();
    }

    private static IncomeStatementSection BuildSection(
        string titleAr,
        string titleEn,
        List<int> accountIds,
        Dictionary<int, (decimal TotalDebit, decimal TotalCredit)> balanceLookup,
        Dictionary<int, Account> accountsMap,
        Dictionary<int, List<int>> leafDescendantsMap,
        HashSet<int>? allowedIds,
        bool isRevenue,
        HashSet<int>? trackedMappedLeaves)
    {
        var section = new IncomeStatementSection { TitleAr = titleAr, TitleEn = titleEn };
        decimal sectionTotal = 0m;

        foreach (var accId in accountIds)
        {
            if (!accountsMap.TryGetValue(accId, out var acc)) continue;

            var idsToAggregate = acc.IsSummary
                ? (leafDescendantsMap.TryGetValue(acc.Id, out var desc) ? desc.Concat(new[] { accId }).ToList() : new List<int> { accId })
                : new List<int> { accId };

            decimal balanceSum = 0m;
            bool hasAnyAllowed = false;

            foreach (var id in idsToAggregate.Distinct())
            {
                if (allowedIds != null && !allowedIds.Contains(id)) continue;
                hasAnyAllowed = true;
                trackedMappedLeaves?.Add(id);

                if (balanceLookup.TryGetValue(id, out var bal))
                {
                    decimal net = isRevenue ? (bal.TotalCredit - bal.TotalDebit) : (bal.TotalDebit - bal.TotalCredit);
                    balanceSum += net;
                }
            }

            if (hasAnyAllowed && (balanceSum != 0 || !acc.IsSummary))
            {
                section.Items.Add(new IncomeStatementItem
                {
                    AccountId = acc.Id,
                    AccountCode = acc.AccountCode,
                    AccountNameAr = acc.AccountNameAr,
                    AccountNameEn = acc.AccountNameEn,
                    Balance = balanceSum
                });
                sectionTotal += balanceSum;
            }
        }

        section.Total = sectionTotal;
        return section;
    }
}
