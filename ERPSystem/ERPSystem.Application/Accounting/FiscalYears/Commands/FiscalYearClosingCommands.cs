using ERPSystem.Application.Accounting.Services;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.FiscalYears.Commands;

public class CloseFiscalPeriodCommand : IRequest<bool>
{
    public int PeriodId { get; set; }
}

public class CloseFiscalPeriodCommandHandler : IRequestHandler<CloseFiscalPeriodCommand, bool>
{
    private readonly IERPDbContext _context;
    public CloseFiscalPeriodCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(CloseFiscalPeriodCommand request, CancellationToken cancellationToken)
    {
        var period = await _context.FiscalPeriods
            .Include(p => p.FiscalYear)
            .FirstOrDefaultAsync(p => p.Id == request.PeriodId, cancellationToken);

        if (period == null) throw new Exception("الفترة المالية غير موجودة.");
        if (period.IsClosed) throw new Exception("الفترة المالية مغلقة بالفعل.");

        bool hasDrafts = await _context.JournalEntries
            .AsNoTracking()
            .AnyAsync(j => j.FiscalPeriodId == period.Id && j.Status == JournalEntryStatus.Draft, cancellationToken);
        if (hasDrafts)
            throw new Exception($"لا يمكن إقفال الفترة '{period.PeriodName}' لوجود قيود مسودة غير مرحلة بها. يرجى ترحيلها أو حذفها أولاً.");

        period.IsClosed = true;
        period.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}

public class ReopenFiscalPeriodCommand : IRequest<bool>
{
    public int PeriodId { get; set; }
}

public class ReopenFiscalPeriodCommandHandler : IRequestHandler<ReopenFiscalPeriodCommand, bool>
{
    private readonly IERPDbContext _context;
    public ReopenFiscalPeriodCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(ReopenFiscalPeriodCommand request, CancellationToken cancellationToken)
    {
        var period = await _context.FiscalPeriods
            .Include(p => p.FiscalYear)
            .FirstOrDefaultAsync(p => p.Id == request.PeriodId, cancellationToken);

        if (period == null) throw new Exception("الفترة المالية غير موجودة.");
        if (period.FiscalYear.IsClosed)
            throw new Exception("لا يمكن إعادة فتح فترة تابعة لسنة مالية مغلقة. قم بإعادة فتح السنة المالية أولاً.");
        if (!period.IsClosed)
            throw new Exception("الفترة المالية مفتوحة بالفعل.");

        period.IsClosed = false;
        period.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}

public class CloseFiscalYearCommand : IRequest<int?>
{
    public int FiscalYearId { get; set; }
    public int? RetainedEarningsAccountId { get; set; }
    public bool CarryForwardBalances { get; set; } = true;
    public bool AutoCloseOpenPeriods { get; set; } = true;
}

public class CloseFiscalYearCommandHandler : IRequestHandler<CloseFiscalYearCommand, int?>
{
    private readonly IERPDbContext _context;
    private readonly ICurrentUserService? _currentUserService;

    public CloseFiscalYearCommandHandler(IERPDbContext context, ICurrentUserService? currentUserService = null)
    {
        _context = context;
        _currentUserService = currentUserService;
    }

    public async Task<int?> Handle(CloseFiscalYearCommand request, CancellationToken cancellationToken)
    {
        var year = await _context.FiscalYears
            .Include(y => y.Periods)
            .FirstOrDefaultAsync(y => y.Id == request.FiscalYearId, cancellationToken);

        if (year == null) throw new Exception("السنة المالية غير موجودة.");
        if (year.IsClosed) throw new Exception("السنة المالية مغلقة بالفعل.");

        var periodIds = year.Periods.Select(p => p.Id).ToList();

        bool hasDrafts = await _context.JournalEntries
            .AsNoTracking()
            .AnyAsync(j => periodIds.Contains(j.FiscalPeriodId) && j.Status == JournalEntryStatus.Draft, cancellationToken);
        if (hasDrafts)
            throw new Exception($"لا يمكن إقفال السنة المالية '{year.YearName}' لوجود قيود مسودة غير مرحلة.");

        if (!request.AutoCloseOpenPeriods && year.Periods.Any(p => !p.IsClosed))
            throw new Exception("يرجى إقفال جميع الفترات الشهرية أولاً قبل إقفال السنة المالية.");

        var settings = await _context.AccountingSettings.FirstOrDefaultAsync(cancellationToken);
        int? retainedId = request.RetainedEarningsAccountId ?? settings?.RetainedEarningsAccountId;
        if (!retainedId.HasValue || retainedId.Value <= 0)
            throw new Exception("يرجى تحديد حساب الأرباح المحتجزة (Retained Earnings) لإتمام الإقفال السنوي.");

        var retainedAcc = await _context.Accounts
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == retainedId.Value, cancellationToken);
        if (retainedAcc == null || retainedAcc.IsSummary || !retainedAcc.IsActive)
            throw new Exception("حساب الأرباح المحتجزة المحدد يجب أن يكون حساباً فرعياً نشطاً.");

        if (settings != null && request.RetainedEarningsAccountId.HasValue && settings.RetainedEarningsAccountId != retainedId)
        {
            settings.RetainedEarningsAccountId = retainedId;
            settings.UpdatedAt = DateTime.UtcNow;
        }

        // Compute Revenue & Expense balances for the fiscal year in base currency
        var pnlLines = await _context.JournalEntryLines
            .AsNoTracking()
            .Include(l => l.Account)
            .Where(l => l.JournalEntry.Status == JournalEntryStatus.Posted
                     && periodIds.Contains(l.JournalEntry.FiscalPeriodId)
                     && (l.Account.AccountType == AccountType.Revenue || l.Account.AccountType == AccountType.Expense))
            .GroupBy(l => new { l.AccountId, l.Account.AccountType, l.Account.AccountNameAr })
            .Select(g => new
            {
                g.Key.AccountId,
                g.Key.AccountType,
                g.Key.AccountNameAr,
                TotalDebit = g.Sum(x => x.BaseDebitAmount),
                TotalCredit = g.Sum(x => x.BaseCreditAmount)
            })
            .ToListAsync(cancellationToken);

        var closingPeriod = year.Periods.OrderByDescending(p => p.PeriodNumber).FirstOrDefault()
            ?? throw new Exception("السنة المالية لا تحتوي على فترات.");

        var baseCurr = await _context.Currencies
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken)
            ?? throw new Exception("لا توجد عملة أساسية في النظام.");

        int? closingEntryId = null;

        using var tx = _context.Database.ProviderName != "Microsoft.EntityFrameworkCore.InMemory"
            ? await _context.Database.BeginTransactionAsync(cancellationToken)
            : null;

        var jeLines = new List<JournalEntryLine>();
        decimal netProfit = 0m;
        int lineOrder = 1;

        foreach (var item in pnlLines)
        {
            // Net Credit balance = TotalCredit - TotalDebit
            var netCredit = item.TotalCredit - item.TotalDebit;
            if (netCredit == 0) continue;

            if (netCredit > 0)
            {
                // Close Credit balance by Debiting the account
                jeLines.Add(new JournalEntryLine
                {
                    AccountId = item.AccountId,
                    DebitAmount = netCredit,
                    CreditAmount = 0,
                    BaseDebitAmount = netCredit,
                    BaseCreditAmount = 0,
                    Description = $"إقفال حساب {item.AccountNameAr} للسنة المالية {year.YearName}",
                    LineOrder = lineOrder++
                });
                netProfit += netCredit;
            }
            else
            {
                // Close Debit balance by Crediting the account
                var absVal = Math.Abs(netCredit);
                jeLines.Add(new JournalEntryLine
                {
                    AccountId = item.AccountId,
                    DebitAmount = 0,
                    CreditAmount = absVal,
                    BaseDebitAmount = 0,
                    BaseCreditAmount = absVal,
                    Description = $"إقفال حساب {item.AccountNameAr} للسنة المالية {year.YearName}",
                    LineOrder = lineOrder++
                });
                netProfit -= absVal;
            }
        }

        if (jeLines.Any())
        {
            if (netProfit > 0)
            {
                jeLines.Add(new JournalEntryLine
                {
                    AccountId = retainedAcc.Id,
                    DebitAmount = 0,
                    CreditAmount = netProfit,
                    BaseDebitAmount = 0,
                    BaseCreditAmount = netProfit,
                    Description = $"ترحيل صافي ربح السنة المالية {year.YearName} إلى الأرباح المحتجزة",
                    LineOrder = lineOrder++
                });
            }
            else if (netProfit < 0)
            {
                var loss = Math.Abs(netProfit);
                jeLines.Add(new JournalEntryLine
                {
                    AccountId = retainedAcc.Id,
                    DebitAmount = loss,
                    CreditAmount = 0,
                    BaseDebitAmount = loss,
                    BaseCreditAmount = 0,
                    Description = $"ترحيل صافي خسارة السنة المالية {year.YearName} إلى الأرباح المحتجزة",
                    LineOrder = lineOrder++
                });
            }

            if (jeLines.Count >= 2)
            {
                var entryNumber = await AccountingTreeHelper.GetNextJournalEntryNumberAsync(_context, cancellationToken);
                var closingEntry = new JournalEntry
                {
                    EntryNumber = entryNumber,
                    EntryDate = year.EndDate.Date,
                    Description = $"قيد إقفال السنة المالية {year.YearName}",
                    Reference = $"CLOSE-{year.YearName}",
                    Status = JournalEntryStatus.Posted,
                    FiscalPeriodId = closingPeriod.Id,
                    CurrencyId = baseCurr.Id,
                    ExchangeRate = 1m,
                    PostedAt = DateTime.UtcNow,
                    PostedBy = _currentUserService?.Username ?? "System",
                    CreatedAt = DateTime.UtcNow,
                    Lines = jeLines
                };

                _context.JournalEntries.Add(closingEntry);
                await _context.SaveChangesAsync(cancellationToken);
                closingEntryId = closingEntry.Id;
                year.ClosingJournalEntryId = closingEntry.Id;
            }
        }

        // Carry forward Balance Sheet ending balances into next fiscal year's FiscalYearOpeningBalances if next year exists
        if (request.CarryForwardBalances)
        {
            var nextYear = await _context.FiscalYears
                .OrderBy(y => y.StartDate)
                .FirstOrDefaultAsync(y => y.StartDate > year.EndDate, cancellationToken);

            if (nextYear != null)
            {
                await CarryForwardToFiscalYearAsync(year, nextYear, cancellationToken);
            }
        }

        foreach (var p in year.Periods)
        {
            p.IsClosed = true;
            p.UpdatedAt = DateTime.UtcNow;
        }

        year.IsClosed = true;
        year.ClosedAt = DateTime.UtcNow;
        year.ClosedBy = _currentUserService?.Username ?? "System";
        year.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
        if (tx != null) await tx.CommitAsync(cancellationToken);

        return closingEntryId;
    }

    private async Task CarryForwardToFiscalYearAsync(FiscalYear closedYear, FiscalYear nextYear, CancellationToken cancellationToken)
    {
        var bsAccounts = await _context.Accounts
            .AsNoTracking()
            .Where(a => !a.IsSummary && (a.AccountType == AccountType.Asset || a.AccountType == AccountType.Liability || a.AccountType == AccountType.Equity))
            .ToListAsync(cancellationToken);

        var closedBaselineStart = await AccountingTreeHelper.GetOpeningBaselineStartDateAsync(_context, closedYear.StartDate, cancellationToken);
        var excludedOpeningJeIds = await AccountingTreeHelper.GetExcludedOpeningJournalEntryIdsAsync(_context, cancellationToken);
        var openingMap = await AccountingTreeHelper.GetOpeningBalancesByAccountAsync(_context, bsAccounts, closedYear.StartDate, null, cancellationToken);
        var bsIds = bsAccounts.Select(a => a.Id).ToHashSet();

        var endExclusive = AccountingTreeHelper.EndOfDayExclusive(closedYear.EndDate);
        var transQuery = _context.JournalEntryLines
            .AsNoTracking()
            .Where(l => l.JournalEntry.Status == JournalEntryStatus.Posted
                     && l.JournalEntry.EntryDate < endExclusive
                     && bsIds.Contains(l.AccountId));

        if (closedBaselineStart.HasValue)
            transQuery = transQuery.Where(l => l.JournalEntry.EntryDate >= closedBaselineStart.Value);

        if (excludedOpeningJeIds.Any())
            transQuery = transQuery.Where(l => !excludedOpeningJeIds.Contains(l.JournalEntryId));

        var transMap = await transQuery
            .GroupBy(l => l.AccountId)
            .Select(g => new
            {
                AccountId = g.Key,
                Debit = g.Sum(x => x.BaseDebitAmount),
                Credit = g.Sum(x => x.BaseCreditAmount)
            })
            .ToDictionaryAsync(x => x.AccountId, cancellationToken);

        var oldNextObs = await _context.FiscalYearOpeningBalances
            .Where(ob => ob.FiscalYearId == nextYear.Id)
            .ToListAsync(cancellationToken);
        if (oldNextObs.Any())
        {
            _context.FiscalYearOpeningBalances.RemoveRange(oldNextObs);
        }

        foreach (var acc in bsAccounts)
        {
            var ob = openingMap.TryGetValue(acc.Id, out var o) ? o : (0m, 0m);
            var tr = transMap.TryGetValue(acc.Id, out var t) ? (t.Debit, t.Credit) : (0m, 0m);

            var rawDebit = ob.Item1 + tr.Item1;
            var rawCredit = ob.Item2 + tr.Item2;
            var net = rawDebit - rawCredit;
            if (net == 0) continue;

            _context.FiscalYearOpeningBalances.Add(new FiscalYearOpeningBalance
            {
                FiscalYearId = nextYear.Id,
                AccountId = acc.Id,
                DebitBalance = net > 0 ? net : 0m,
                CreditBalance = net < 0 ? Math.Abs(net) : 0m,
                Notes = $"ترحيل أرصدة ختامية من السنة المالية {closedYear.YearName}",
                CreatedAt = DateTime.UtcNow
            });
        }
    }
}

public class ReopenFiscalYearCommand : IRequest<bool>
{
    public int FiscalYearId { get; set; }
}

public class ReopenFiscalYearCommandHandler : IRequestHandler<ReopenFiscalYearCommand, bool>
{
    private readonly IERPDbContext _context;
    public ReopenFiscalYearCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(ReopenFiscalYearCommand request, CancellationToken cancellationToken)
    {
        var year = await _context.FiscalYears
            .Include(y => y.Periods)
            .FirstOrDefaultAsync(y => y.Id == request.FiscalYearId, cancellationToken);

        if (year == null) throw new Exception("السنة المالية غير موجودة.");
        if (!year.IsClosed) throw new Exception("السنة المالية مفتوحة بالفعل.");

        bool hasLaterClosedYear = await _context.FiscalYears
            .AsNoTracking()
            .AnyAsync(y => y.StartDate > year.EndDate && y.IsClosed, cancellationToken);
        if (hasLaterClosedYear)
            throw new Exception("لا يمكن إعادة فتح سنة مالية توجد بعدها سنة مالية مغلقة بالفعل.");

        using var tx = _context.Database.ProviderName != "Microsoft.EntityFrameworkCore.InMemory"
            ? await _context.Database.BeginTransactionAsync(cancellationToken)
            : null;

        if (year.ClosingJournalEntryId.HasValue)
        {
            var closingEntry = await _context.JournalEntries
                .Include(j => j.Lines)
                .FirstOrDefaultAsync(j => j.Id == year.ClosingJournalEntryId.Value, cancellationToken);
            if (closingEntry != null)
            {
                _context.JournalEntryLines.RemoveRange(closingEntry.Lines);
                _context.JournalEntries.Remove(closingEntry);
            }
            year.ClosingJournalEntryId = null;
        }

        year.IsClosed = false;
        year.ClosedAt = null;
        year.ClosedBy = null;
        year.UpdatedAt = DateTime.UtcNow;

        foreach (var p in year.Periods)
        {
            p.IsClosed = false;
            p.UpdatedAt = DateTime.UtcNow;
        }

        await _context.SaveChangesAsync(cancellationToken);
        if (tx != null) await tx.CommitAsync(cancellationToken);
        return true;
    }
}
