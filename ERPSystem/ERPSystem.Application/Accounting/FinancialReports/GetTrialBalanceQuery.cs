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

public class GetTrialBalanceQuery : IRequest<TrialBalanceResult>
{
    public DateTime FromDate { get; set; }
    public DateTime ToDate { get; set; }
    public int? CostCenterId { get; set; }
}

public class TrialBalanceResult
{
    public List<TrialBalanceLine> Lines { get; set; } = new();
    
    public decimal TotalOpeningDebit { get; set; }
    public decimal TotalOpeningCredit { get; set; }
    
    public decimal TotalPeriodDebit { get; set; }
    public decimal TotalPeriodCredit { get; set; }
    
    public decimal TotalClosingDebit { get; set; }
    public decimal TotalClosingCredit { get; set; }
}

public class TrialBalanceLine
{
    public int AccountId { get; set; }
    public string AccountCode { get; set; } = string.Empty;
    public string AccountNameAr { get; set; } = string.Empty;
    public string AccountNameEn { get; set; } = string.Empty;
    public bool IsSummary { get; set; }
    public int Level { get; set; }
    public int? ParentAccountId { get; set; }

    public decimal OpeningDebit { get; set; }
    public decimal OpeningCredit { get; set; }
    
    public decimal PeriodDebit { get; set; }
    public decimal PeriodCredit { get; set; }
    
    public decimal ClosingDebit { get; set; }
    public decimal ClosingCredit { get; set; }
}

public class GetTrialBalanceQueryHandler : IRequestHandler<GetTrialBalanceQuery, TrialBalanceResult>
{
    private readonly IERPDbContext _context;

    public GetTrialBalanceQueryHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<TrialBalanceResult> Handle(GetTrialBalanceQuery request, CancellationToken cancellationToken)
    {
        // 1. Fetch all accounts ordered by AccountCode
        var accounts = await _context.Accounts
            .AsNoTracking()
            .OrderBy(a => a.AccountCode)
            .ToListAsync(cancellationToken);

        // 2. Query opening transactions (before FromDate)
        var prevQuery = _context.JournalEntryLines
            .AsNoTracking()
            .Where(l => l.JournalEntry.Status == JournalEntryStatus.Posted
                     && l.JournalEntry.EntryDate < request.FromDate);

        List<int>? costCenterIds = null;
        if (request.CostCenterId.HasValue)
        {
            costCenterIds = await GetCostCenterAndDescendants(request.CostCenterId.Value, cancellationToken);
            prevQuery = prevQuery.Where(l => l.CostCenterId.HasValue && costCenterIds.Contains(l.CostCenterId.Value));
        }

        var prevBalances = await prevQuery
            .GroupBy(l => l.AccountId)
            .Select(g => new
            {
                AccountId = g.Key,
                TotalDebit = g.Sum(l => l.DebitAmount),
                TotalCredit = g.Sum(l => l.CreditAmount)
            })
            .ToListAsync(cancellationToken);

        var prevLookup = prevBalances.ToDictionary(b => b.AccountId);

        // 3. Query period transactions (FromDate to ToDate)
        var periodQuery = _context.JournalEntryLines
            .AsNoTracking()
            .Where(l => l.JournalEntry.Status == JournalEntryStatus.Posted
                     && l.JournalEntry.EntryDate >= request.FromDate
                     && l.JournalEntry.EntryDate <= request.ToDate);

        if (request.CostCenterId.HasValue && costCenterIds != null)
        {
            periodQuery = periodQuery.Where(l => l.CostCenterId.HasValue && costCenterIds.Contains(l.CostCenterId.Value));
        }

        var periodBalances = await periodQuery
            .GroupBy(l => l.AccountId)
            .Select(g => new
            {
                AccountId = g.Key,
                TotalDebit = g.Sum(l => l.DebitAmount),
                TotalCredit = g.Sum(l => l.CreditAmount)
            })
            .ToListAsync(cancellationToken);

        var periodLookup = periodBalances.ToDictionary(b => b.AccountId);

        // 4. Calculate raw values for each leaf account
        var linesList = new List<TrialBalanceLine>();

        foreach (var acc in accounts)
        {
            var line = new TrialBalanceLine
            {
                AccountId = acc.Id,
                AccountCode = acc.AccountCode,
                AccountNameAr = acc.AccountNameAr,
                AccountNameEn = acc.AccountNameEn,
                IsSummary = acc.IsSummary,
                Level = acc.Level,
                ParentAccountId = acc.ParentAccountId
            };

            if (!acc.IsSummary)
            {
                // Initial opening balance from accounts metadata
                decimal initDebit = 0;
                decimal initCredit = 0;

                if (acc.AccountNature == AccountNature.Debit)
                {
                    if (acc.OpeningBalance >= 0) initDebit = acc.OpeningBalance;
                    else initCredit = Math.Abs(acc.OpeningBalance);
                }
                else
                {
                    if (acc.OpeningBalance >= 0) initCredit = acc.OpeningBalance;
                    else initDebit = Math.Abs(acc.OpeningBalance);
                }

                // Previous posted transactions
                decimal prevDebit = 0;
                decimal prevCredit = 0;
                if (prevLookup.TryGetValue(acc.Id, out var prev))
                {
                    prevDebit = prev.TotalDebit;
                    prevCredit = prev.TotalCredit;
                }

                // Net opening balance
                decimal openingDebitRaw = initDebit + prevDebit;
                decimal openingCreditRaw = initCredit + prevCredit;

                if (openingDebitRaw > openingCreditRaw)
                {
                    line.OpeningDebit = openingDebitRaw - openingCreditRaw;
                    line.OpeningCredit = 0;
                }
                else
                {
                    line.OpeningCredit = openingCreditRaw - openingDebitRaw;
                    line.OpeningDebit = 0;
                }

                // Period transactions
                if (periodLookup.TryGetValue(acc.Id, out var period))
                {
                    line.PeriodDebit = period.TotalDebit;
                    line.PeriodCredit = period.TotalCredit;
                }

                // Net closing balance
                decimal closingDebitRaw = line.OpeningDebit + line.PeriodDebit;
                decimal closingCreditRaw = line.OpeningCredit + line.PeriodCredit;

                if (closingDebitRaw > closingCreditRaw)
                {
                    line.ClosingDebit = closingDebitRaw - closingCreditRaw;
                    line.ClosingCredit = 0;
                }
                else
                {
                    line.ClosingCredit = closingCreditRaw - closingDebitRaw;
                    line.ClosingDebit = 0;
                }
            }

            linesList.Add(line);
        }

        // 5. Roll up leaf values to summary accounts
        // We calculate each summary account's values by summing all of its leaf descendants
        var leafLines = linesList.Where(l => !l.IsSummary).ToList();

        foreach (var line in linesList)
        {
            if (line.IsSummary)
            {
                // Find all leaf descendants (accounts whose code starts with parent code)
                var descendants = leafLines
                    .Where(l => l.AccountCode.StartsWith(line.AccountCode))
                    .ToList();

                line.OpeningDebit = descendants.Sum(d => d.OpeningDebit);
                line.OpeningCredit = descendants.Sum(d => d.OpeningCredit);
                
                line.PeriodDebit = descendants.Sum(d => d.PeriodDebit);
                line.PeriodCredit = descendants.Sum(d => d.PeriodCredit);
                
                line.ClosingDebit = descendants.Sum(d => d.ClosingDebit);
                line.ClosingCredit = descendants.Sum(d => d.ClosingCredit);
            }
        }

        // 6. Calculate total sums for top-level accounts (Level 1) to return in the result
        var topLevelLines = linesList.Where(l => l.Level == 1).ToList();

        var result = new TrialBalanceResult
        {
            Lines = linesList,
            TotalOpeningDebit = topLevelLines.Sum(l => l.OpeningDebit),
            TotalOpeningCredit = topLevelLines.Sum(l => l.OpeningCredit),
            TotalPeriodDebit = topLevelLines.Sum(l => l.PeriodDebit),
            TotalPeriodCredit = topLevelLines.Sum(l => l.PeriodCredit),
            TotalClosingDebit = topLevelLines.Sum(l => l.ClosingDebit),
            TotalClosingCredit = topLevelLines.Sum(l => l.ClosingCredit)
        };

        return result;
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
