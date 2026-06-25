using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.Accounting.FinancialReports;

public class GetIncomeStatementQuery : IRequest<IncomeStatementResult>
{
    public DateTime FromDate { get; set; }
    public DateTime ToDate { get; set; }
    public int? CostCenterId { get; set; }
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
    public string AccountCode { get; set; } = string.Empty;
    public string AccountNameAr { get; set; } = string.Empty;
    public string AccountNameEn { get; set; } = string.Empty;
    public decimal Balance { get; set; }
}

public class GetIncomeStatementQueryHandler : IRequestHandler<GetIncomeStatementQuery, IncomeStatementResult>
{
    private readonly IERPDbContext _context;

    public GetIncomeStatementQueryHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<IncomeStatementResult> Handle(GetIncomeStatementQuery request, CancellationToken cancellationToken)
    {
        // 1. Fetch settings
        var settings = await _context.AccountingSettings.FirstOrDefaultAsync(cancellationToken);
        
        bool isConfigured = settings != null && (
            !string.IsNullOrEmpty(settings.IncomeStatementRevenueAccounts) ||
            !string.IsNullOrEmpty(settings.IncomeStatementCOGSAccounts) ||
            !string.IsNullOrEmpty(settings.IncomeStatementAdminExpensesAccounts) ||
            !string.IsNullOrEmpty(settings.IncomeStatementSellingExpensesAccounts) ||
            !string.IsNullOrEmpty(settings.IncomeStatementOtherRevenuesAccounts) ||
            !string.IsNullOrEmpty(settings.IncomeStatementOtherExpensesAccounts)
        );

        // 2. Fetch all accounts (we need them for descriptions and codes)
        var accounts = await _context.Accounts.AsNoTracking().ToListAsync(cancellationToken);
        var accountsMap = accounts.ToDictionary(a => a.Id);

        // 3. Query general ledger movements for the period
        var entryQuery = _context.JournalEntryLines
            .AsNoTracking()
            .Where(l => l.JournalEntry.Status == JournalEntryStatus.Posted
                     && l.JournalEntry.EntryDate >= request.FromDate
                     && l.JournalEntry.EntryDate <= request.ToDate);

        if (request.CostCenterId.HasValue)
        {
            var costCenterIds = await GetCostCenterAndDescendants(request.CostCenterId.Value, cancellationToken);
            entryQuery = entryQuery.Where(l => l.CostCenterId.HasValue && costCenterIds.Contains(l.CostCenterId.Value));
        }

        var periodBalances = await entryQuery
            .GroupBy(l => l.AccountId)
            .Select(g => new
            {
                AccountId = g.Key,
                TotalDebit = g.Sum(l => l.DebitAmount),
                TotalCredit = g.Sum(l => l.CreditAmount)
            })
            .ToListAsync(cancellationToken);

        var balanceLookup = periodBalances.ToDictionary(
            b => b.AccountId,
            b => (TotalDebit: b.TotalDebit, TotalCredit: b.TotalCredit)
        );

        // Result object
        var result = new IncomeStatementResult { IsConfigured = isConfigured };

        if (isConfigured && settings != null)
        {
            // Parse mapped IDs
            var revenueIds = ParseIds(settings.IncomeStatementRevenueAccounts);
            var cogsIds = ParseIds(settings.IncomeStatementCOGSAccounts);
            var adminIds = ParseIds(settings.IncomeStatementAdminExpensesAccounts);
            var sellingIds = ParseIds(settings.IncomeStatementSellingExpensesAccounts);
            var otherRevIds = ParseIds(settings.IncomeStatementOtherRevenuesAccounts);
            var otherExpIds = ParseIds(settings.IncomeStatementOtherExpensesAccounts);

            // Fetch and build sections
            var revenueSection = BuildSection("الإيرادات التشغيلية / المبيعات", "Operating Revenues / Sales", revenueIds, balanceLookup, accountsMap, isRevenue: true);
            var cogsSection = BuildSection("تكلفة المبيعات", "Cost of Sales / COGS", cogsIds, balanceLookup, accountsMap, isRevenue: false);
            var adminSection = BuildSection("المصاريف الإدارية والعمومية", "Administrative & General Expenses", adminIds, balanceLookup, accountsMap, isRevenue: false);
            var sellingSection = BuildSection("المصاريف البيعية والتسويقية", "Selling & Distribution Expenses", sellingIds, balanceLookup, accountsMap, isRevenue: false);
            var otherRevSection = BuildSection("إيرادات أخرى", "Other Revenues", otherRevIds, balanceLookup, accountsMap, isRevenue: true);
            var otherExpSection = BuildSection("مصاريف أخرى", "Other Expenses", otherExpIds, balanceLookup, accountsMap, isRevenue: false);

            result.TotalOperatingRevenues = revenueSection.Total;
            result.TotalCOGS = cogsSection.Total;
            result.GrossProfit = result.TotalOperatingRevenues - result.TotalCOGS;

            result.TotalAdminExpenses = adminSection.Total;
            result.TotalSellingExpenses = sellingSection.Total;
            result.OperatingIncome = result.GrossProfit - (result.TotalAdminExpenses + result.TotalSellingExpenses);

            result.TotalOtherRevenues = otherRevSection.Total;
            result.TotalOtherExpenses = otherExpSection.Total;
            result.NetIncome = result.OperatingIncome + result.TotalOtherRevenues - result.TotalOtherExpenses;

            result.Sections.Add(revenueSection);
            result.Sections.Add(cogsSection);
            result.Sections.Add(adminSection);
            result.Sections.Add(sellingSection);
            result.Sections.Add(otherRevSection);
            result.Sections.Add(otherExpSection);
        }
        else
        {
            // FALLBACK MODE: Group by AccountType
            var revenueIds = accounts.Where(a => a.AccountType == AccountType.Revenue && !a.IsSummary).Select(a => a.Id).ToList();
            var expenseIds = accounts.Where(a => a.AccountType == AccountType.Expense && !a.IsSummary).Select(a => a.Id).ToList();

            var revenueSection = BuildSection("إجمالي الإيرادات", "Total Revenues", revenueIds, balanceLookup, accountsMap, isRevenue: true);
            var expenseSection = BuildSection("إجمالي المصروفات", "Total Expenses", expenseIds, balanceLookup, accountsMap, isRevenue: false);

            result.TotalOperatingRevenues = revenueSection.Total;
            result.TotalCOGS = 0;
            result.GrossProfit = revenueSection.Total;

            result.TotalAdminExpenses = expenseSection.Total;
            result.TotalSellingExpenses = 0;
            result.OperatingIncome = result.GrossProfit - expenseSection.Total;

            result.TotalOtherRevenues = 0;
            result.TotalOtherExpenses = 0;
            result.NetIncome = result.OperatingIncome;

            result.Sections.Add(revenueSection);
            result.Sections.Add(expenseSection);
        }

        return result;
    }

    private List<int> ParseIds(string commaSeparated)
    {
        if (string.IsNullOrWhiteSpace(commaSeparated)) return new();
        return commaSeparated.Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(s => int.TryParse(s, out var id) ? id : 0)
            .Where(id => id > 0)
            .ToList();
    }

    private IncomeStatementSection BuildSection(string titleAr, string titleEn, List<int> accountIds, 
        Dictionary<int, (decimal TotalDebit, decimal TotalCredit)> balanceLookup, Dictionary<int, Account> accountsMap, bool isRevenue)
    {
        var section = new IncomeStatementSection { TitleAr = titleAr, TitleEn = titleEn };
        decimal sectionTotal = 0;

        foreach (var accId in accountIds)
        {
            if (accountsMap.TryGetValue(accId, out var acc))
            {
                // We must aggregate descendants if this is a summary account
                var idsToAggregate = new List<int>();
                if (acc.IsSummary)
                {
                    idsToAggregate.AddRange(accountsMap.Values
                        .Where(a => !a.IsSummary && a.AccountCode.StartsWith(acc.AccountCode))
                        .Select(a => a.Id));
                }
                else
                {
                    idsToAggregate.Add(accId);
                }

                decimal balanceSum = 0;
                foreach (var id in idsToAggregate)
                {
                    if (balanceLookup.TryGetValue(id, out var bal))
                    {
                        decimal net = isRevenue ? (bal.TotalCredit - bal.TotalDebit) : (bal.TotalDebit - bal.TotalCredit);
                        balanceSum += net;
                    }
                }

                if (balanceSum != 0 || !acc.IsSummary) // Include leaf accounts even with 0 balance for complete mapping visibility
                {
                    section.Items.Add(new IncomeStatementItem
                    {
                        AccountCode = acc.AccountCode,
                        AccountNameAr = acc.AccountNameAr,
                        AccountNameEn = acc.AccountNameEn,
                        Balance = balanceSum
                    });
                    sectionTotal += balanceSum;
                }
            }
        }

        section.Total = sectionTotal;
        return section;
    }

    private async Task<List<int>> GetCostCenterAndDescendants(int parentId, CancellationToken cancellationToken)
    {
        var allCostCenters = await _context.CostCenters.AsNoTracking().ToListAsync(cancellationToken);
        var result = new List<int> { parentId };
        
        void AddChildren(int pId)
        {
            var children = allCostCenters.Where(c => c.ParentId == pId).Select(c => c.Id).ToList();
            foreach (var childId in children)
            {
                if (!result.Contains(childId))
                {
                    result.Add(childId);
                    AddChildren(childId);
                }
            }
        }
        
        AddChildren(parentId);
        return result;
    }
}
