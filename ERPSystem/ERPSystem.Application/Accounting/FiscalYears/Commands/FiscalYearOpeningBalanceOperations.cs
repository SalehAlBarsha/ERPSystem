using ERPSystem.Application.Accounting.Services;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.FiscalYears.Commands;

public class FiscalYearOpeningBalanceDto
{
    public int Id { get; set; }
    public int FiscalYearId { get; set; }
    public int AccountId { get; set; }
    public string AccountCode { get; set; } = string.Empty;
    public string AccountNameAr { get; set; } = string.Empty;
    public decimal DebitBalance { get; set; }
    public decimal CreditBalance { get; set; }
    public int? CostCenterId { get; set; }
    public string? CostCenterName { get; set; }
    public int? CustomerId { get; set; }
    public int? VendorId { get; set; }
    public string? Notes { get; set; }
}

public class GetFiscalYearOpeningBalancesQuery : IRequest<List<FiscalYearOpeningBalanceDto>>
{
    public int FiscalYearId { get; set; }
}

public class GetFiscalYearOpeningBalancesQueryHandler : IRequestHandler<GetFiscalYearOpeningBalancesQuery, List<FiscalYearOpeningBalanceDto>>
{
    private readonly IERPDbContext _context;
    public GetFiscalYearOpeningBalancesQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<FiscalYearOpeningBalanceDto>> Handle(GetFiscalYearOpeningBalancesQuery request, CancellationToken cancellationToken)
    {
        return await _context.FiscalYearOpeningBalances
            .AsNoTracking()
            .Include(ob => ob.Account)
            .Include(ob => ob.CostCenter)
            .Where(ob => ob.FiscalYearId == request.FiscalYearId)
            .OrderBy(ob => ob.Account.AccountCode)
            .Select(ob => new FiscalYearOpeningBalanceDto
            {
                Id = ob.Id,
                FiscalYearId = ob.FiscalYearId,
                AccountId = ob.AccountId,
                AccountCode = ob.Account.AccountCode,
                AccountNameAr = ob.Account.AccountNameAr,
                DebitBalance = ob.DebitBalance,
                CreditBalance = ob.CreditBalance,
                CostCenterId = ob.CostCenterId,
                CostCenterName = ob.CostCenter != null ? ob.CostCenter.NameAr : null,
                CustomerId = ob.CustomerId,
                VendorId = ob.VendorId,
                Notes = ob.Notes
            })
            .ToListAsync(cancellationToken);
    }
}

public class OpeningBalanceLineInput
{
    public int AccountId { get; set; }
    public decimal DebitBalance { get; set; }
    public decimal CreditBalance { get; set; }
    public int? CostCenterId { get; set; }
    public int? CustomerId { get; set; }
    public int? VendorId { get; set; }
    public string? Notes { get; set; }
}

public class SaveFiscalYearOpeningBalancesCommand : IRequest<bool>
{
    public int FiscalYearId { get; set; }
    public bool RequireBalanced { get; set; } = true;
    public bool GenerateOpeningJournalEntry { get; set; } = false;
    public List<OpeningBalanceLineInput> Lines { get; set; } = new();
}

public class SaveFiscalYearOpeningBalancesCommandHandler : IRequestHandler<SaveFiscalYearOpeningBalancesCommand, bool>
{
    private readonly IERPDbContext _context;
    private readonly ICurrentUserService? _currentUserService;

    public SaveFiscalYearOpeningBalancesCommandHandler(IERPDbContext context, ICurrentUserService? currentUserService = null)
    {
        _context = context;
        _currentUserService = currentUserService;
    }

    public async Task<bool> Handle(SaveFiscalYearOpeningBalancesCommand request, CancellationToken cancellationToken)
    {
        var year = await _context.FiscalYears
            .Include(y => y.Periods)
            .FirstOrDefaultAsync(y => y.Id == request.FiscalYearId, cancellationToken);
        if (year == null) throw new Exception("السنة المالية غير موجودة.");
        if (year.IsClosed) throw new Exception("لا يمكن تعديل الأرصدة الافتتاحية لسنة مالية مغلقة.");

        foreach (var line in request.Lines)
        {
            if (line.DebitBalance < 0 || line.CreditBalance < 0)
                throw new Exception("لا يمكن إدخال مبالغ سالبة في الأرصدة الافتتاحية.");
            if (line.DebitBalance > 0 && line.CreditBalance > 0)
                throw new Exception("كل سطر يجب أن يحتوي على رصيد مدين أو دائن فقط.");
        }

        var activeLines = request.Lines.Where(l => l.DebitBalance > 0 || l.CreditBalance > 0).ToList();
        var totalDebit = activeLines.Sum(l => l.DebitBalance);
        var totalCredit = activeLines.Sum(l => l.CreditBalance);

        if ((request.RequireBalanced || request.GenerateOpeningJournalEntry) && totalDebit != totalCredit)
            throw new Exception($"الأرصدة الافتتاحية غير متوازنة. إجمالي المدين ({totalDebit:N2}) لا يساوي إجمالي الدائن ({totalCredit:N2}).");

        var accountIds = activeLines.Select(l => l.AccountId).Distinct().ToList();
        if (accountIds.Any())
        {
            var accounts = await _context.Accounts
                .AsNoTracking()
                .Where(a => accountIds.Contains(a.Id))
                .ToListAsync(cancellationToken);
            if (accounts.Count != accountIds.Count)
                throw new Exception("يوجد حساب غير موجود في دليل الحسابات.");
            if (accounts.Any(a => a.IsSummary || !a.IsActive))
                throw new Exception("الأرصدة الافتتاحية يجب أن تُسجل على حسابات فرعية نشطة فقط.");
        }

        var existing = await _context.FiscalYearOpeningBalances
            .Where(ob => ob.FiscalYearId == year.Id)
            .ToListAsync(cancellationToken);
        _context.FiscalYearOpeningBalances.RemoveRange(existing);

        foreach (var line in activeLines)
        {
            _context.FiscalYearOpeningBalances.Add(new FiscalYearOpeningBalance
            {
                FiscalYearId = year.Id,
                AccountId = line.AccountId,
                DebitBalance = line.DebitBalance,
                CreditBalance = line.CreditBalance,
                CostCenterId = line.CostCenterId,
                CustomerId = line.CustomerId,
                VendorId = line.VendorId,
                Notes = line.Notes,
                CreatedAt = DateTime.UtcNow
            });
        }

        if (request.GenerateOpeningJournalEntry && activeLines.Count >= 2)
        {
            var firstPeriod = year.Periods.OrderBy(p => p.PeriodNumber).FirstOrDefault()
                ?? throw new Exception("السنة المالية لا تحتوي على فترات.");
            if (firstPeriod.IsClosed)
                throw new Exception("الفترة الأولى من السنة المالية مغلقة.");

            var baseCurr = await _context.Currencies
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken)
                ?? throw new Exception("لا توجد عملة أساسية.");

            if (year.OpeningJournalEntryId.HasValue)
            {
                var oldOpening = await _context.JournalEntries
                    .Include(j => j.Lines)
                    .FirstOrDefaultAsync(j => j.Id == year.OpeningJournalEntryId.Value, cancellationToken);
                if (oldOpening != null)
                {
                    _context.JournalEntryLines.RemoveRange(oldOpening.Lines);
                    _context.JournalEntries.Remove(oldOpening);
                }
            }

            var entryNumber = await AccountingTreeHelper.GetNextJournalEntryNumberAsync(_context, cancellationToken);
            var openingEntry = new JournalEntry
            {
                EntryNumber = entryNumber,
                EntryDate = year.StartDate.Date,
                Description = $"القيد الافتتاحي للسنة المالية {year.YearName}",
                Reference = $"OPEN-{year.YearName}",
                Status = JournalEntryStatus.Posted,
                FiscalPeriodId = firstPeriod.Id,
                CurrencyId = baseCurr.Id,
                ExchangeRate = 1m,
                PostedAt = DateTime.UtcNow,
                PostedBy = _currentUserService?.Username ?? "System",
                CreatedAt = DateTime.UtcNow,
                Lines = activeLines.Select((l, idx) => new JournalEntryLine
                {
                    AccountId = l.AccountId,
                    DebitAmount = l.DebitBalance,
                    CreditAmount = l.CreditBalance,
                    BaseDebitAmount = l.DebitBalance,
                    BaseCreditAmount = l.CreditBalance,
                    CostCenterId = l.CostCenterId,
                    CustomerId = l.CustomerId,
                    VendorId = l.VendorId,
                    Description = l.Notes ?? $"رصيد افتتاحي {year.YearName}",
                    LineOrder = idx + 1
                }).ToList()
            };

            _context.JournalEntries.Add(openingEntry);
            await _context.SaveChangesAsync(cancellationToken);
            year.OpeningJournalEntryId = openingEntry.Id;
        }

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
