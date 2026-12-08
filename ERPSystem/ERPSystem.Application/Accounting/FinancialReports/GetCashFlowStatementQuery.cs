using ERPSystem.Application.Accounting.Services;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.FinancialReports;

public class GetCashFlowStatementQuery : IRequest<CashFlowStatementResult>
{
    public DateTime FromDate { get; set; }
    public DateTime ToDate { get; set; }
    public int? CostCenterId { get; set; }
    public string? UserId { get; set; }
}

public class CashFlowLineItem
{
    public string AccountCode { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public decimal Amount { get; set; }
}

public class CashFlowSection
{
    public string TitleAr { get; set; } = string.Empty;
    public List<CashFlowLineItem> Items { get; set; } = new();
    public decimal Total => Items.Sum(i => i.Amount);
}

public class CashFlowStatementResult
{
    public DateTime FromDate { get; set; }
    public DateTime ToDate { get; set; }
    public decimal NetIncome { get; set; }
    public CashFlowSection OperatingActivities { get; set; } = new() { TitleAr = "التدفقات النقدية من الأنشطة التشغيلية" };
    public CashFlowSection InvestingActivities { get; set; } = new() { TitleAr = "التدفقات النقدية من الأنشطة الاستثمارية" };
    public CashFlowSection FinancingActivities { get; set; } = new() { TitleAr = "التدفقات النقدية من الأنشطة التمويلية" };
    public decimal NetCashFlow { get; set; }
    public decimal OpeningCashBalance { get; set; }
    public decimal ClosingCashBalance { get; set; }
    public decimal LedgerClosingCashBalance { get; set; }
}

public class GetCashFlowStatementQueryHandler : IRequestHandler<GetCashFlowStatementQuery, CashFlowStatementResult>
{
    private readonly IERPDbContext _context;
    public GetCashFlowStatementQueryHandler(IERPDbContext context) => _context = context;

    public async Task<CashFlowStatementResult> Handle(GetCashFlowStatementQuery request, CancellationToken cancellationToken)
    {
        var fromDate = request.FromDate.Date;
        var toDateExclusive = AccountingTreeHelper.EndOfDayExclusive(request.ToDate);

        var accounts = await _context.Accounts
            .AsNoTracking()
            .Where(a => !a.IsSummary)
            .OrderBy(a => a.AccountCode)
            .ToListAsync(cancellationToken);

        var allowedIds = await AccountingTreeHelper.GetAllowedAccountIdsAsync(_context, request.UserId, cancellationToken);
        if (allowedIds != null)
            accounts = accounts.Where(a => allowedIds.Contains(a.Id)).ToList();

        List<int>? costCenterIds = request.CostCenterId.HasValue
            ? await AccountingTreeHelper.GetCostCenterAndDescendantsAsync(_context, request.CostCenterId.Value, cancellationToken)
            : null;

        // Identify Cash & Bank accounts via explicit CashFlowCategory + linked Safes/Banks + name fallback
        var safeAccIds = await _context.Safes.AsNoTracking().Select(s => s.AccountId).ToListAsync(cancellationToken);
        var bankAccIds = await _context.Banks.AsNoTracking().Select(b => b.AccountId).ToListAsync(cancellationToken);
        var cashAccountIds = safeAccIds.Concat(bankAccIds).ToHashSet();

        foreach (var a in accounts.Where(a => a.CashFlowCategory == CashFlowCategory.CashAndEquivalents))
            cashAccountIds.Add(a.Id);

        if (!cashAccountIds.Any())
        {
            foreach (var a in accounts.Where(a => a.AccountType == AccountType.Asset))
            {
                if (a.AccountNameAr.Contains("خزين") || a.AccountNameAr.Contains("صندوق") ||
                    a.AccountNameAr.Contains("بنك") || a.AccountNameAr.Contains("نقد"))
                {
                    cashAccountIds.Add(a.Id);
                }
            }
        }

        // Base posted lines query (excluding reference OpeningJournalEntryId in FiscalYearTable mode)
        var excludedOpeningJeIds = await AccountingTreeHelper.GetExcludedOpeningJournalEntryIdsAsync(_context, cancellationToken);
        var linesQuery = _context.JournalEntryLines
            .AsNoTracking()
            .Where(l => l.JournalEntry.Status == JournalEntryStatus.Posted);

        if (excludedOpeningJeIds.Any())
            linesQuery = linesQuery.Where(l => !excludedOpeningJeIds.Contains(l.JournalEntryId));

        if (costCenterIds != null)
            linesQuery = linesQuery.Where(l => l.CostCenterId.HasValue && costCenterIds.Contains(l.CostCenterId.Value));

        var baselineStart = await AccountingTreeHelper.GetOpeningBaselineStartDateAsync(_context, fromDate, cancellationToken);
        var openingTableMap = await AccountingTreeHelper.GetOpeningBalancesByAccountAsync(_context, accounts, fromDate, costCenterIds, cancellationToken);

        // 1. Opening and Closing Cash balance
        var priorCashQuery = linesQuery.Where(l => cashAccountIds.Contains(l.AccountId) && l.JournalEntry.EntryDate < fromDate);
        if (baselineStart.HasValue)
            priorCashQuery = priorCashQuery.Where(l => l.JournalEntry.EntryDate >= baselineStart.Value);

        var priorCash = await priorCashQuery
            .GroupBy(l => 1)
            .Select(g => new
            {
                Debit = g.Sum(x => x.BaseDebitAmount != 0 ? x.BaseDebitAmount : x.DebitAmount),
                Credit = g.Sum(x => x.BaseCreditAmount != 0 ? x.BaseCreditAmount : x.CreditAmount)
            })
            .FirstOrDefaultAsync(cancellationToken);

        decimal openingCash = 0m;
        foreach (var cid in cashAccountIds)
        {
            if (openingTableMap.TryGetValue(cid, out var ob))
                openingCash += ob.Debit - ob.Credit;
        }
        openingCash += (priorCash?.Debit ?? 0m) - (priorCash?.Credit ?? 0m);

        var periodAgg = await linesQuery
            .Where(l => l.JournalEntry.EntryDate >= fromDate && l.JournalEntry.EntryDate < toDateExclusive)
            .GroupBy(l => l.AccountId)
            .Select(g => new
            {
                AccountId = g.Key,
                Debit = g.Sum(x => x.BaseDebitAmount != 0 ? x.BaseDebitAmount : x.DebitAmount),
                Credit = g.Sum(x => x.BaseCreditAmount != 0 ? x.BaseCreditAmount : x.CreditAmount)
            })
            .ToDictionaryAsync(x => x.AccountId, cancellationToken);

        decimal periodCashChange = 0m;
        foreach (var cid in cashAccountIds)
        {
            if (periodAgg.TryGetValue(cid, out var pc))
                periodCashChange += pc.Debit - pc.Credit;
        }

        // Exclude Fiscal Year Closing entries from Operating/Financing distortion if period spans year-end
        var closedEntryIds = await _context.FiscalYears
            .AsNoTracking()
            .Where(y => y.ClosingJournalEntryId.HasValue)
            .Select(y => y.ClosingJournalEntryId!.Value)
            .ToListAsync(cancellationToken);

        var periodNonClosingAgg = await linesQuery
            .Where(l => l.JournalEntry.EntryDate >= fromDate
                     && l.JournalEntry.EntryDate < toDateExclusive
                     && !closedEntryIds.Contains(l.JournalEntryId))
            .GroupBy(l => l.AccountId)
            .Select(g => new
            {
                AccountId = g.Key,
                Debit = g.Sum(x => x.BaseDebitAmount != 0 ? x.BaseDebitAmount : x.DebitAmount),
                Credit = g.Sum(x => x.BaseCreditAmount != 0 ? x.BaseCreditAmount : x.CreditAmount)
            })
            .ToDictionaryAsync(x => x.AccountId, cancellationToken);

        var result = new CashFlowStatementResult
        {
            FromDate = fromDate,
            ToDate = request.ToDate.Date,
            OpeningCashBalance = openingCash,
            LedgerClosingCashBalance = openingCash + periodCashChange
        };

        // 2. Net Income (before closing entries)
        decimal netIncome = 0m;
        foreach (var acc in accounts.Where(a => a.AccountType == AccountType.Revenue || a.AccountType == AccountType.Expense))
        {
            if (periodNonClosingAgg.TryGetValue(acc.Id, out var tx))
                netIncome += tx.Credit - tx.Debit;
        }
        result.NetIncome = netIncome;
        result.OperatingActivities.Items.Add(new CashFlowLineItem
        {
            AccountCode = "NI",
            Description = "صافي الربح / (الخسارة) للفترة",
            Amount = netIncome
        });

        // 3. Classify non-cash Asset, Liability, Equity movements (IAS 7 Indirect Method)
        foreach (var acc in accounts)
        {
            if (cashAccountIds.Contains(acc.Id)) continue;
            if (!periodNonClosingAgg.TryGetValue(acc.Id, out var tx)) continue;

            // Cash impact = Credit - Debit (increase in Asset = negative cash impact; increase in Liability/Equity = positive)
            decimal cashImpact = tx.Credit - tx.Debit;
            if (cashImpact == 0) continue;

            var cat = acc.CashFlowCategory;
            if (cat == CashFlowCategory.Auto)
            {
                bool isContraNonCash = acc.AccountNameAr.Contains("مجمع إهلاك") ||
                                       acc.AccountNameAr.Contains("مجمع استهلاك") ||
                                       acc.AccountNameAr.Contains("مخصص");

                if (isContraNonCash)
                {
                    cat = CashFlowCategory.NonCashOperatingAdjustment;
                }
                else if (acc.AccountType == AccountType.Asset)
                {
                    bool isFixedAsset = acc.AccountCode.StartsWith("12") ||
                                        acc.AccountNameAr.Contains("أصل ثابت") ||
                                        acc.AccountNameAr.Contains("أصول ثابتة") ||
                                        acc.AccountNameAr.Contains("معدات") ||
                                        acc.AccountNameAr.Contains("أثاث") ||
                                        acc.AccountNameAr.Contains("سيارات") ||
                                        acc.AccountNameAr.Contains("عقار");
                    cat = isFixedAsset ? CashFlowCategory.InvestingActivity : CashFlowCategory.OperatingWorkingCapital;
                }
                else if (acc.AccountType == AccountType.Liability)
                {
                    bool isFinancing = acc.AccountCode.StartsWith("22") ||
                                       acc.AccountNameAr.Contains("قرض") ||
                                       acc.AccountNameAr.Contains("قروض") ||
                                       acc.AccountNameAr.Contains("تمويل");
                    cat = isFinancing ? CashFlowCategory.FinancingActivity : CashFlowCategory.OperatingWorkingCapital;
                }
                else if (acc.AccountType == AccountType.Equity)
                {
                    cat = CashFlowCategory.FinancingActivity;
                }
                else
                {
                    continue;
                }
            }

            switch (cat)
            {
                case CashFlowCategory.NonCashOperatingAdjustment:
                    result.OperatingActivities.Items.Add(new CashFlowLineItem
                    {
                        AccountCode = acc.AccountCode,
                        Description = $"تسوية غير نقدية: {acc.AccountNameAr}",
                        Amount = cashImpact
                    });
                    break;
                case CashFlowCategory.OperatingWorkingCapital:
                    result.OperatingActivities.Items.Add(new CashFlowLineItem
                    {
                        AccountCode = acc.AccountCode,
                        Description = $"التغير في {acc.AccountNameAr}",
                        Amount = cashImpact
                    });
                    break;
                case CashFlowCategory.InvestingActivity:
                    result.InvestingActivities.Items.Add(new CashFlowLineItem
                    {
                        AccountCode = acc.AccountCode,
                        Description = acc.AccountNameAr,
                        Amount = cashImpact
                    });
                    break;
                case CashFlowCategory.FinancingActivity:
                    result.FinancingActivities.Items.Add(new CashFlowLineItem
                    {
                        AccountCode = acc.AccountCode,
                        Description = acc.AccountNameAr,
                        Amount = cashImpact
                    });
                    break;
            }
        }

        result.NetCashFlow = result.OperatingActivities.Total + result.InvestingActivities.Total + result.FinancingActivities.Total;
        result.ClosingCashBalance = result.OpeningCashBalance + result.NetCashFlow;

        return result;
    }
}
