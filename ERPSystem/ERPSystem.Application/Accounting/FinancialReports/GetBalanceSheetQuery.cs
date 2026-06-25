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

public class GetBalanceSheetQuery : IRequest<BalanceSheetResult>
{
    public DateTime ToDate { get; set; }
    public int? CostCenterId { get; set; }
}

public class BalanceSheetResult
{
    public DateTime AsOfDate { get; set; }
    
    public List<BalanceSheetLine> Assets { get; set; } = new();
    public decimal TotalAssets { get; set; }
    
    public List<BalanceSheetLine> Liabilities { get; set; } = new();
    public decimal TotalLiabilities { get; set; }
    
    public List<BalanceSheetLine> Equity { get; set; } = new();
    public decimal TotalEquityWithoutNetIncome { get; set; }
    public decimal CurrentPeriodNetIncome { get; set; }
    public decimal TotalEquity { get; set; }
    
    public decimal TotalLiabilitiesAndEquity { get; set; }
    public bool IsBalanced => Math.Abs(TotalAssets - TotalLiabilitiesAndEquity) < 0.01m;
    public decimal Difference => TotalAssets - TotalLiabilitiesAndEquity;
}

public class BalanceSheetLine
{
    public int AccountId { get; set; }
    public string AccountCode { get; set; } = string.Empty;
    public string AccountNameAr { get; set; } = string.Empty;
    public string AccountNameEn { get; set; } = string.Empty;
    public bool IsSummary { get; set; }
    public int Level { get; set; }
    public int? ParentAccountId { get; set; }
    public decimal Balance { get; set; }
}

public class GetBalanceSheetQueryHandler : IRequestHandler<GetBalanceSheetQuery, BalanceSheetResult>
{
    private readonly IERPDbContext _context;

    public GetBalanceSheetQueryHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<BalanceSheetResult> Handle(GetBalanceSheetQuery request, CancellationToken cancellationToken)
    {
        // 1. Fetch all accounts
        var accounts = await _context.Accounts
            .AsNoTracking()
            .OrderBy(a => a.AccountCode)
            .ToListAsync(cancellationToken);
        var accountsMap = accounts.ToDictionary(a => a.Id);

        // 2. Fetch cost centers in case of hierarchical filter
        List<int>? costCenterIds = null;
        if (request.CostCenterId.HasValue)
        {
            costCenterIds = await GetCostCenterAndDescendants(request.CostCenterId.Value, cancellationToken);
        }

        // 3. Query transaction balances for Balance Sheet accounts (Assets, Liabilities, Equity) up to ToDate
        var transactionQuery = _context.JournalEntryLines
            .AsNoTracking()
            .Where(l => l.JournalEntry.Status == JournalEntryStatus.Posted
                     && l.JournalEntry.EntryDate <= request.ToDate
                     && (l.Account.AccountType == AccountType.Asset || 
                         l.Account.AccountType == AccountType.Liability || 
                         l.Account.AccountType == AccountType.Equity));

        if (request.CostCenterId.HasValue && costCenterIds != null)
        {
            transactionQuery = transactionQuery.Where(l => l.CostCenterId.HasValue && costCenterIds.Contains(l.CostCenterId.Value));
        }

        var transactionBalances = await transactionQuery
            .GroupBy(l => l.AccountId)
            .Select(g => new
            {
                AccountId = g.Key,
                TotalDebit = g.Sum(l => l.DebitAmount),
                TotalCredit = g.Sum(l => l.CreditAmount)
            })
            .ToListAsync(cancellationToken);

        var transLookup = transactionBalances.ToDictionary(tb => tb.AccountId);

        // 4. Query current period Net Income (from start of fiscal year covering ToDate, to ToDate)
        // Find the fiscal year covering request.ToDate
        var fiscalYear = await _context.FiscalYears
            .AsNoTracking()
            .FirstOrDefaultAsync(y => y.StartDate <= request.ToDate && y.EndDate >= request.ToDate, cancellationToken);
        var fromDate = fiscalYear?.StartDate ?? new DateTime(request.ToDate.Year, 1, 1);

        var netIncomeQuery = _context.JournalEntryLines
            .AsNoTracking()
            .Where(l => l.JournalEntry.Status == JournalEntryStatus.Posted
                     && l.JournalEntry.EntryDate >= fromDate
                     && l.JournalEntry.EntryDate <= request.ToDate
                     && (l.Account.AccountType == AccountType.Revenue || 
                         l.Account.AccountType == AccountType.Expense));

        if (request.CostCenterId.HasValue && costCenterIds != null)
        {
            netIncomeQuery = netIncomeQuery.Where(l => l.CostCenterId.HasValue && costCenterIds.Contains(l.CostCenterId.Value));
        }

        var netIncomeBalances = await netIncomeQuery
            .GroupBy(l => new { l.AccountId, l.Account.AccountType })
            .Select(g => new
            {
                AccountId = g.Key.AccountId,
                AccountType = g.Key.AccountType,
                TotalDebit = g.Sum(l => l.DebitAmount),
                TotalCredit = g.Sum(l => l.CreditAmount)
            })
            .ToListAsync(cancellationToken);

        decimal totalRevenues = 0;
        decimal totalExpenses = 0;

        foreach (var bal in netIncomeBalances)
        {
            if (bal.AccountType == AccountType.Revenue)
            {
                totalRevenues += (bal.TotalCredit - bal.TotalDebit);
            }
            else
            {
                totalExpenses += (bal.TotalDebit - bal.TotalCredit);
            }
        }

        decimal currentPeriodNetIncome = totalRevenues - totalExpenses;

        // 5. Calculate balances for each leaf account
        var allLines = new List<BalanceSheetLine>();

        foreach (var acc in accounts)
        {
            if (acc.AccountType != AccountType.Asset && 
                acc.AccountType != AccountType.Liability && 
                acc.AccountType != AccountType.Equity)
            {
                continue;
            }

            var line = new BalanceSheetLine
            {
                AccountId = acc.Id,
                AccountCode = acc.AccountCode,
                AccountNameAr = acc.AccountNameAr,
                AccountNameEn = acc.AccountNameEn,
                IsSummary = acc.IsSummary,
                Level = acc.Level,
                ParentAccountId = acc.ParentAccountId,
                Balance = 0
            };

            if (!acc.IsSummary)
            {
                decimal totalDebit = 0;
                decimal totalCredit = 0;

                if (transLookup.TryGetValue(acc.Id, out var trans))
                {
                    totalDebit = trans.TotalDebit;
                    totalCredit = trans.TotalCredit;
                }

                if (acc.AccountType == AccountType.Asset)
                {
                    line.Balance = (acc.AccountNature == AccountNature.Debit ? acc.OpeningBalance : -acc.OpeningBalance) 
                                   + (totalDebit - totalCredit);
                }
                else // Liability or Equity
                {
                    line.Balance = (acc.AccountNature == AccountNature.Credit ? acc.OpeningBalance : -acc.OpeningBalance) 
                                   + (totalCredit - totalDebit);
                }
            }

            allLines.Add(line);
        }

        // 6. Roll up leaf values to summary accounts
        var leafLines = allLines.Where(l => !l.IsSummary).ToList();
        foreach (var line in allLines)
        {
            if (line.IsSummary)
            {
                var descendants = leafLines
                    .Where(l => l.AccountCode.StartsWith(line.AccountCode))
                    .ToList();
                line.Balance = descendants.Sum(d => d.Balance);
            }
        }

        // 7. Split into sections and calculate totals
        var assets = allLines.Where(l => accountsMap[l.AccountId].AccountType == AccountType.Asset).ToList();
        var liabilities = allLines.Where(l => accountsMap[l.AccountId].AccountType == AccountType.Liability).ToList();
        var equity = allLines.Where(l => accountsMap[l.AccountId].AccountType == AccountType.Equity).ToList();

        decimal totalAssets = assets.Where(l => l.Level == 1).Sum(l => l.Balance);
        decimal totalLiabilities = liabilities.Where(l => l.Level == 1).Sum(l => l.Balance);
        decimal totalEquityWithoutNetIncome = equity.Where(l => l.Level == 1).Sum(l => l.Balance);
        decimal totalEquity = totalEquityWithoutNetIncome + currentPeriodNetIncome;
        decimal totalLiabilitiesAndEquity = totalLiabilities + totalEquity;

        return new BalanceSheetResult
        {
            AsOfDate = request.ToDate,
            Assets = assets,
            TotalAssets = totalAssets,
            Liabilities = liabilities,
            TotalLiabilities = totalLiabilities,
            Equity = equity,
            TotalEquityWithoutNetIncome = totalEquityWithoutNetIncome,
            CurrentPeriodNetIncome = currentPeriodNetIncome,
            TotalEquity = totalEquity,
            TotalLiabilitiesAndEquity = totalLiabilitiesAndEquity
        };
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
