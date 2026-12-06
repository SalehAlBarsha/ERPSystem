using ERPSystem.Application.Accounting.Dashboard.DTOs;
using ERPSystem.Application.Accounting.Services;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.Dashboard.Queries;

public record GetDashboardStatsQuery : IRequest<DashboardStatsDto>;

public class GetDashboardStatsQueryHandler : IRequestHandler<GetDashboardStatsQuery, DashboardStatsDto>
{
    private readonly IERPDbContext _context;

    public GetDashboardStatsQueryHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<DashboardStatsDto> Handle(GetDashboardStatsQuery request, CancellationToken cancellationToken)
    {
        var result = new DashboardStatsDto();
        var today = DateTime.Today;
        var currentYear = today.Year;
        var sixMonthsAgo = new DateTime(today.Year, today.Month, 1).AddMonths(-5);

        // 1. Journal entry counts
        result.TotalJournalEntries = await _context.JournalEntries.AsNoTracking().CountAsync(cancellationToken);
        result.DraftEntriesCount = await _context.JournalEntries.AsNoTracking().CountAsync(e => e.Status == JournalEntryStatus.Draft, cancellationToken);

        // 2. Fiscal year / period status
        var activeYear = await _context.FiscalYears
            .AsNoTracking()
            .Include(y => y.Periods)
            .Where(y => y.StartDate <= today && y.EndDate >= today)
            .FirstOrDefaultAsync(cancellationToken);

        result.ActiveFiscalYearName = activeYear?.YearName;
        result.HasActiveOpenFiscalPeriod = activeYear != null && !activeYear.IsClosed &&
            activeYear.Periods.Any(p => !p.IsClosed && p.StartDate.Date <= today && p.EndDate.Date >= today);

        if (activeYear == null)
        {
            result.Alerts.Add($"لا توجد سنة مالية معرفة تغطي تاريخ اليوم ({today:yyyy/MM/dd}).");
        }
        else if (!result.HasActiveOpenFiscalPeriod)
        {
            result.Alerts.Add($"الفترة المالية الحالية ضمن السنة '{activeYear.YearName}' مغلقة أو غير معرفة.");
        }
        else if ((activeYear.EndDate.Date - today).TotalDays <= 14)
        {
            result.Alerts.Add($"السنة المالية '{activeYear.YearName}' تقترب من نهايتها ({activeYear.EndDate:yyyy/MM/dd}).");
        }

        // 3. Revenues & Expenses for the active fiscal year (or current calendar year fallback)
        var pnlStart = activeYear?.StartDate.Date ?? new DateTime(currentYear, 1, 1);
        var pnlEndExclusive = AccountingTreeHelper.EndOfDayExclusive(activeYear?.EndDate ?? new DateTime(currentYear, 12, 31));
        var queryStart = pnlStart < sixMonthsAgo ? pnlStart : sixMonthsAgo;

        var accounts = await _context.Accounts
            .AsNoTracking()
            .Where(a => !a.IsSummary)
            .ToListAsync(cancellationToken);

        var revenueAccountIds = accounts.Where(a => a.AccountType == AccountType.Revenue).Select(a => a.Id).ToHashSet();
        var expenseAccountIds = accounts.Where(a => a.AccountType == AccountType.Expense).Select(a => a.Id).ToHashSet();

        var closingEntryIds = await _context.FiscalYears
            .AsNoTracking()
            .Where(y => y.ClosingJournalEntryId.HasValue)
            .Select(y => y.ClosingJournalEntryId!.Value)
            .ToListAsync(cancellationToken);

        var lines = await _context.JournalEntryLines
            .AsNoTracking()
            .Include(l => l.JournalEntry)
            .Where(l => l.JournalEntry.Status == JournalEntryStatus.Posted
                     && l.JournalEntry.EntryDate >= queryStart
                     && l.JournalEntry.EntryDate < pnlEndExclusive
                     && !closingEntryIds.Contains(l.JournalEntryId)
                     && (revenueAccountIds.Contains(l.AccountId) || expenseAccountIds.Contains(l.AccountId)))
            .Select(l => new
            {
                l.AccountId,
                l.JournalEntry.EntryDate,
                Debit = l.BaseDebitAmount != 0 ? l.BaseDebitAmount : l.DebitAmount,
                Credit = l.BaseCreditAmount != 0 ? l.BaseCreditAmount : l.CreditAmount
            })
            .ToListAsync(cancellationToken);

        var periodLines = lines.Where(l => l.EntryDate >= pnlStart && l.EntryDate < pnlEndExclusive).ToList();
        result.TotalRevenues = periodLines.Where(l => revenueAccountIds.Contains(l.AccountId)).Sum(l => l.Credit - l.Debit);
        result.TotalExpenses = periodLines.Where(l => expenseAccountIds.Contains(l.AccountId)).Sum(l => l.Debit - l.Credit);
        result.NetProfit = result.TotalRevenues - result.TotalExpenses;

        // 4. Cash & Bank balance + Receivables / Payables KPIs
        var safeBankAccIds = (await _context.Safes.AsNoTracking().Select(s => s.AccountId).ToListAsync(cancellationToken))
            .Concat(await _context.Banks.AsNoTracking().Select(b => b.AccountId).ToListAsync(cancellationToken))
            .Distinct()
            .ToList();

        if (safeBankAccIds.Any())
        {
            var cashAccounts = accounts.Where(a => safeBankAccIds.Contains(a.Id)).ToList();
            var cashOb = await AccountingTreeHelper.GetOpeningBalancesByAccountAsync(_context, cashAccounts, today, null, cancellationToken);
            var cashStart = await AccountingTreeHelper.GetOpeningBaselineStartDateAsync(_context, today, cancellationToken);

            var cashLinesQuery = _context.JournalEntryLines
                .AsNoTracking()
                .Where(l => safeBankAccIds.Contains(l.AccountId) && l.JournalEntry.Status == JournalEntryStatus.Posted);
            if (cashStart.HasValue)
                cashLinesQuery = cashLinesQuery.Where(l => l.JournalEntry.EntryDate >= cashStart.Value);

            var cashTx = await cashLinesQuery
                .GroupBy(l => 1)
                .Select(g => new
                {
                    Debit = g.Sum(x => x.BaseDebitAmount != 0 ? x.BaseDebitAmount : x.DebitAmount),
                    Credit = g.Sum(x => x.BaseCreditAmount != 0 ? x.BaseCreditAmount : x.CreditAmount)
                })
                .FirstOrDefaultAsync(cancellationToken);

            decimal obCash = cashOb.Values.Sum(v => v.Debit - v.Credit);
            result.CashAndBankBalance = obCash + ((cashTx?.Debit ?? 0m) - (cashTx?.Credit ?? 0m));
        }

        var balanceSource = await PartyBalanceService.GetBalanceSourceAsync(_context, cancellationToken);
        if (balanceSource == PartyBalanceSource.DynamicGL)
        {
            var custIds = await _context.Customers.AsNoTracking().Select(c => c.Id).ToListAsync(cancellationToken);
            var vendIds = await _context.Vendors.AsNoTracking().Select(v => v.Id).ToListAsync(cancellationToken);
            var dynCust = await PartyBalanceService.ComputeDynamicCustomerBalancesAsync(_context, custIds, cancellationToken);
            var dynVend = await PartyBalanceService.ComputeDynamicVendorBalancesAsync(_context, vendIds, cancellationToken);
            result.TotalReceivables = dynCust.Values.Sum();
            result.TotalPayables = dynVend.Values.Sum();
        }
        else
        {
            result.TotalReceivables = await _context.Customers.AsNoTracking().SumAsync(c => (decimal?)c.Balance, cancellationToken) ?? 0m;
            result.TotalPayables = await _context.Vendors.AsNoTracking().SumAsync(v => (decimal?)v.Balance, cancellationToken) ?? 0m;
        }

        // 5. Pending Checks Under Collection
        var pendingChecks = await _context.Vouchers
            .AsNoTracking()
            .Where(v => v.PaymentMethod == PaymentMethod.Check && v.CheckStatus == CheckStatus.UnderCollection)
            .Select(v => v.TotalAmount)
            .ToListAsync(cancellationToken);
        result.PendingChecksCount = pendingChecks.Count;
        result.PendingChecksTotal = pendingChecks.Sum();

        if (result.PendingChecksCount > 0)
        {
            result.Alerts.Add($"يوجد {result.PendingChecksCount} شيك تحت التحصيل / قيد الصرف بإجمالي {result.PendingChecksTotal:N2}.");
        }

        // 6. Monthly Activities (Last 6 months across year boundaries)
        for (int i = 5; i >= 0; i--)
        {
            var targetDate = new DateTime(today.Year, today.Month, 1).AddMonths(-i);
            var mStart = targetDate;
            var mEnd = targetDate.AddMonths(1);

            var mLines = lines.Where(l => l.EntryDate >= mStart && l.EntryDate < mEnd).ToList();
            decimal mRev = mLines.Where(l => revenueAccountIds.Contains(l.AccountId)).Sum(l => l.Credit - l.Debit);
            decimal mExp = mLines.Where(l => expenseAccountIds.Contains(l.AccountId)).Sum(l => l.Debit - l.Credit);

            result.MonthlyActivities.Add(new MonthlyActivityDto
            {
                Month = targetDate.ToString("yyyy/MM"),
                Revenue = mRev,
                Expense = mExp
            });
        }

        // 7. Recent Journal Entries
        var recentEntries = await _context.JournalEntries
            .AsNoTracking()
            .OrderByDescending(j => j.EntryDate)
            .ThenByDescending(j => j.Id)
            .Take(6)
            .Select(j => new
            {
                j.Id,
                j.EntryNumber,
                j.EntryDate,
                j.Description,
                j.Status,
                Amount = j.Lines.Sum(l => l.BaseDebitAmount != 0 ? l.BaseDebitAmount : l.DebitAmount)
            })
            .ToListAsync(cancellationToken);

        foreach (var e in recentEntries)
        {
            result.RecentTransactions.Add(new RecentTransactionDto
            {
                Id = e.Id.ToString(),
                Type = "قيد يومية",
                Number = e.EntryNumber,
                Date = e.EntryDate,
                Description = e.Description,
                Amount = e.Amount,
                Status = e.Status switch
                {
                    JournalEntryStatus.Posted => "مرحّل",
                    JournalEntryStatus.Draft => "مسودة",
                    JournalEntryStatus.Voided => "ملغى",
                    _ => "غير معروف"
                },
                Route = $"/accounting/journal-entries/{e.Id}"
            });
        }

        // 8. System Alerts
        if (result.DraftEntriesCount > 0)
            result.Alerts.Add($"يوجد {result.DraftEntriesCount} قيود يومية في حالة مسودة تحتاج إلى ترحيل.");

        var hasUnbalanced = await _context.JournalEntries
            .AsNoTracking()
            .Include(j => j.Lines)
            .Where(j => j.Status == JournalEntryStatus.Draft)
            .ToListAsync(cancellationToken);

        int unbalancedCount = hasUnbalanced.Count(j => Math.Abs(j.Lines.Sum(l => l.BaseDebitAmount - l.BaseCreditAmount)) > 0.01m);
        if (unbalancedCount > 0)
            result.Alerts.Add($"تحذير: يوجد {unbalancedCount} قيود مسودة غير متوازنة!");

        return result;
    }
}
