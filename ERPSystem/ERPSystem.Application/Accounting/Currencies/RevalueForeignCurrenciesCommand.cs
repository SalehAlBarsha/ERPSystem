using ERPSystem.Application.Accounting.Services;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.Currencies;

public class FxRevaluationLineDto
{
    public string CurrencyCode { get; set; } = string.Empty;
    public decimal ExchangeRate { get; set; }
    public int AccountId { get; set; }
    public string AccountCode { get; set; } = string.Empty;
    public string AccountNameAr { get; set; } = string.Empty;
    public decimal ForeignNetBalance { get; set; }
    public decimal CurrentBaseBalance { get; set; }
    public decimal RevaluedBaseBalance { get; set; }
    public decimal GainOrLoss { get; set; }
}

public class FxRevaluationResult
{
    public List<int> JournalEntryIds { get; set; } = new();
    public List<string> EntryNumbers { get; set; } = new();
    public decimal NetFxGainOrLoss { get; set; }
    public int LinesCount { get; set; }
    public string Message { get; set; } = string.Empty;
    public List<FxRevaluationLineDto> Items { get; set; } = new();
}

public class RevalueForeignCurrenciesCommand : IRequest<FxRevaluationResult>
{
    public DateTime AsOfDate { get; set; } = DateTime.Today;
    public bool PostEntry { get; set; } = true;
    public string? Notes { get; set; }
}

public class RevalueForeignCurrenciesCommandHandler : IRequestHandler<RevalueForeignCurrenciesCommand, FxRevaluationResult>
{
    private readonly IERPDbContext _context;
    private readonly ICurrentUserService? _currentUserService;

    public RevalueForeignCurrenciesCommandHandler(IERPDbContext context, ICurrentUserService? currentUserService = null)
    {
        _context = context;
        _currentUserService = currentUserService;
    }

    public async Task<FxRevaluationResult> Handle(RevalueForeignCurrenciesCommand request, CancellationToken cancellationToken)
    {
        var asOfDate = request.AsOfDate.Date;
        var toDateExclusive = AccountingTreeHelper.EndOfDayExclusive(asOfDate);

        var openPeriod = await AccountingTreeHelper.GetOpenFiscalPeriodAsync(_context, asOfDate, cancellationToken);

        var baseCurrency = await _context.Currencies
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken)
            ?? throw new Exception("لا توجد عملة أساسية معرفة في النظام.");

        var foreignCurrencies = await _context.Currencies
            .AsNoTracking()
            .Where(c => !c.IsBaseCurrency && c.IsActive)
            .ToListAsync(cancellationToken);

        if (!foreignCurrencies.Any())
        {
            return new FxRevaluationResult
            {
                Message = "لا توجد عملات أجنبية نشطة لإعادة تقييمها."
            };
        }

        var settings = await _context.AccountingSettings.AsNoTracking().FirstOrDefaultAsync(cancellationToken);
        var excludedOpeningJeIds = await AccountingTreeHelper.GetExcludedOpeningJournalEntryIdsAsync(_context, cancellationToken);

        var foreignCurrencyIds = foreignCurrencies.Select(c => c.Id).ToList();
        var revalRefs = foreignCurrencies.Select(c => $"FX-REVAL-{c.Code}").ToHashSet();

        var postedLines = await _context.JournalEntryLines
            .AsNoTracking()
            .Include(l => l.JournalEntry)
            .Include(l => l.Account)
            .Where(l => l.JournalEntry.Status == JournalEntryStatus.Posted
                     && l.JournalEntry.EntryDate < toDateExclusive
                     && !excludedOpeningJeIds.Contains(l.JournalEntryId)
                     && (l.Account.AccountType == AccountType.Asset || l.Account.AccountType == AccountType.Liability)
                     && l.Account.CashFlowCategory != CashFlowCategory.InvestingActivity
                     && l.Account.CashFlowCategory != CashFlowCategory.NonCashOperatingAdjustment
                     && (foreignCurrencyIds.Contains(l.JournalEntry.CurrencyId)
                         || (l.JournalEntry.CurrencyId == baseCurrency.Id && l.JournalEntry.Reference != null && revalRefs.Contains(l.JournalEntry.Reference))))
            .ToListAsync(cancellationToken);

        var result = new FxRevaluationResult();

        foreach (var fc in foreignCurrencies)
        {
            var expectedRef = $"FX-REVAL-{fc.Code}";
            var fcLines = postedLines
                .Where(l => l.JournalEntry.CurrencyId == fc.Id)
                .ToList();

            if (!fcLines.Any()) continue;

            var priorRevalLines = postedLines
                .Where(l => l.JournalEntry.CurrencyId == baseCurrency.Id
                         && l.JournalEntry.Reference == expectedRef
                         && l.AccountId != settings?.FxGainAccountId
                         && l.AccountId != settings?.FxLossAccountId)
                .ToList();

            var keys = fcLines
                .Select(l => (l.AccountId, l.CustomerId, l.VendorId))
                .Concat(priorRevalLines.Select(l => (l.AccountId, l.CustomerId, l.VendorId)))
                .Distinct()
                .ToList();

            var diffs = new List<(int AccountId, int? CustomerId, int? VendorId, string AccountCode, string AccountNameAr, decimal FcNet, decimal BookBase, decimal TargetBase, decimal Diff)>();

            foreach (var key in keys)
            {
                var matchingFc = fcLines.Where(l => l.AccountId == key.AccountId && l.CustomerId == key.CustomerId && l.VendorId == key.VendorId).ToList();
                var matchingReval = priorRevalLines.Where(l => l.AccountId == key.AccountId && l.CustomerId == key.CustomerId && l.VendorId == key.VendorId).ToList();

                decimal fcNet = matchingFc.Sum(l => l.DebitAmount - l.CreditAmount);
                decimal fcBookBaseNet = matchingFc.Sum(l =>
                    (l.BaseDebitAmount != 0 ? l.BaseDebitAmount : l.DebitAmount)
                    - (l.BaseCreditAmount != 0 ? l.BaseCreditAmount : l.CreditAmount));
                decimal priorRevalNet = matchingReval.Sum(l =>
                    (l.BaseDebitAmount != 0 ? l.BaseDebitAmount : l.DebitAmount)
                    - (l.BaseCreditAmount != 0 ? l.BaseCreditAmount : l.CreditAmount));

                decimal currentBaseBalance = Math.Round(fcBookBaseNet + priorRevalNet, 4, MidpointRounding.AwayFromZero);
                decimal targetBaseBalance = Math.Round(fcNet * fc.ExchangeRate, 4, MidpointRounding.AwayFromZero);
                decimal diff = Math.Round(targetBaseBalance - currentBaseBalance, 4, MidpointRounding.AwayFromZero);

                if (Math.Abs(diff) < 0.01m) continue;

                var acc = matchingFc.FirstOrDefault()?.Account ?? matchingReval.First().Account;
                diffs.Add((key.AccountId, key.CustomerId, key.VendorId, acc.AccountCode, acc.AccountNameAr, fcNet, currentBaseBalance, targetBaseBalance, diff));
            }

            if (!diffs.Any()) continue;

            decimal totalGains = diffs.Where(d => d.Diff > 0).Sum(d => d.Diff);
            decimal totalLosses = diffs.Where(d => d.Diff < 0).Sum(d => -d.Diff);

            if (totalGains > 0 && !settings?.FxGainAccountId.HasValue == true)
                throw new Exception("يرجى تحديد حساب أرباح فروق العملة (FX Gain) في إعدادات المحاسبة أولاً.");
            if (totalLosses > 0 && !settings?.FxLossAccountId.HasValue == true)
                throw new Exception("يرجى تحديد حساب خسائر فروق العملة (FX Loss) في إعدادات المحاسبة أولاً.");

            var entryNumber = await AccountingTreeHelper.GetNextJournalEntryNumberAsync(_context, cancellationToken);
            var desc = string.IsNullOrWhiteSpace(request.Notes)
                ? $"إعادة تقييم العملة الأجنبية {fc.Code} بسعر صرف {fc.ExchangeRate:N4} كما في {asOfDate:yyyy/MM/dd}"
                : $"{request.Notes.Trim()} ({fc.Code} @ {fc.ExchangeRate:N4})";

            var je = new JournalEntry
            {
                EntryNumber = entryNumber,
                EntryDate = asOfDate,
                Description = desc,
                Reference = expectedRef,
                Status = request.PostEntry ? JournalEntryStatus.Posted : JournalEntryStatus.Draft,
                PostedAt = request.PostEntry ? DateTime.UtcNow : null,
                PostedBy = request.PostEntry ? (_currentUserService?.Username ?? "System") : null,
                CreatedAt = DateTime.UtcNow,
                CurrencyId = baseCurrency.Id,
                ExchangeRate = 1m,
                FiscalPeriodId = openPeriod.Id,
                Lines = new List<JournalEntryLine>()
            };

            int lineOrder = 1;
            foreach (var d in diffs)
            {
                decimal absDiff = Math.Abs(d.Diff);
                je.Lines.Add(new JournalEntryLine
                {
                    AccountId = d.AccountId,
                    CustomerId = d.CustomerId,
                    VendorId = d.VendorId,
                    DebitAmount = d.Diff > 0 ? absDiff : 0m,
                    CreditAmount = d.Diff < 0 ? absDiff : 0m,
                    BaseDebitAmount = d.Diff > 0 ? absDiff : 0m,
                    BaseCreditAmount = d.Diff < 0 ? absDiff : 0m,
                    Description = $"تسوية فرق عملة {fc.Code} ({d.AccountCode})",
                    LineOrder = lineOrder++
                });

                result.Items.Add(new FxRevaluationLineDto
                {
                    CurrencyCode = fc.Code,
                    ExchangeRate = fc.ExchangeRate,
                    AccountId = d.AccountId,
                    AccountCode = d.AccountCode,
                    AccountNameAr = d.AccountNameAr,
                    ForeignNetBalance = d.FcNet,
                    CurrentBaseBalance = d.BookBase,
                    RevaluedBaseBalance = d.TargetBase,
                    GainOrLoss = d.Diff
                });
            }

            if (totalGains > 0)
            {
                je.Lines.Add(new JournalEntryLine
                {
                    AccountId = settings!.FxGainAccountId!.Value,
                    DebitAmount = 0m,
                    CreditAmount = totalGains,
                    BaseDebitAmount = 0m,
                    BaseCreditAmount = totalGains,
                    Description = $"أرباح فروق تقييم عملة {fc.Code}",
                    LineOrder = lineOrder++
                });
            }

            if (totalLosses > 0)
            {
                je.Lines.Add(new JournalEntryLine
                {
                    AccountId = settings!.FxLossAccountId!.Value,
                    DebitAmount = totalLosses,
                    CreditAmount = 0m,
                    BaseDebitAmount = totalLosses,
                    BaseCreditAmount = 0m,
                    Description = $"خسائر فروق تقييم عملة {fc.Code}",
                    LineOrder = lineOrder++
                });
            }

            _context.JournalEntries.Add(je);

            if (request.PostEntry)
            {
                await PartyBalanceService.ApplyJournalEntryToPartiesAsync(_context, je, isReversal: false, "FxRevaluation", cancellationToken);
            }

            await _context.SaveChangesAsync(cancellationToken);

            result.JournalEntryIds.Add(je.Id);
            result.EntryNumbers.Add(je.EntryNumber);
            result.NetFxGainOrLoss += totalGains - totalLosses;
            result.LinesCount += diffs.Count;
        }

        result.Message = result.JournalEntryIds.Any()
            ? $"تم إنشاء {result.JournalEntryIds.Count} قيد لإعادة تقييم العملات الأجنبية بنجاح."
            : "لا توجد فروق عملات أجنبية تستدعي إعادة التقييم كما في التاريخ المحدد.";

        return result;
    }
}
