using ERPSystem.Application.Accounting.Services;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.Banks;

public class BankReconciliationLineDto
{
    public int Id { get; set; }
    public int JournalEntryLineId { get; set; }
    public DateTime TransactionDate { get; set; }
    public string EntryNumber { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public decimal DebitAmount { get; set; }
    public decimal CreditAmount { get; set; }
    public bool IsCleared { get; set; }
}

public class BankReconciliationDto
{
    public int Id { get; set; }
    public int BankId { get; set; }
    public string BankName { get; set; } = string.Empty;
    public string BankAccountCode { get; set; } = string.Empty;
    public DateTime StatementDate { get; set; }
    public decimal StatementEndingBalance { get; set; }
    public decimal BookBalance { get; set; }
    public decimal ClearedBalance { get; set; }
    public decimal BankChargesAmount { get; set; }
    public decimal BankInterestAmount { get; set; }
    public string? Notes { get; set; }
    public BankReconciliationStatus Status { get; set; }
    public int? AdjustmentJournalEntryId { get; set; }
    public decimal Difference => Math.Round(
        (StatementEndingBalance + UnclearedDeposits - UnclearedPayments)
        - (BookBalance + BankInterestAmount - BankChargesAmount), 2);
    public decimal UnclearedDeposits => Lines.Where(l => !l.IsCleared).Sum(l => l.DebitAmount);
    public decimal UnclearedPayments => Lines.Where(l => !l.IsCleared).Sum(l => l.CreditAmount);
    public List<BankReconciliationLineDto> Lines { get; set; } = new();
}

public class GetBankReconciliationsQuery : IRequest<List<BankReconciliationDto>>
{
    public int? BankId { get; set; }
    public string? CurrentUserId { get; set; }
}

public class GetBankReconciliationsQueryHandler : IRequestHandler<GetBankReconciliationsQuery, List<BankReconciliationDto>>
{
    private readonly IERPDbContext _context;
    public GetBankReconciliationsQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<BankReconciliationDto>> Handle(GetBankReconciliationsQuery request, CancellationToken cancellationToken)
    {
        var q = _context.BankReconciliations
            .AsNoTracking()
            .Include(r => r.Bank).ThenInclude(b => b.Account)
            .Include(r => r.Lines)
            .AsQueryable();

        if (request.BankId.HasValue)
            q = q.Where(r => r.BankId == request.BankId.Value);

        if (!string.IsNullOrEmpty(request.CurrentUserId))
            q = q.Where(r => _context.UserBanks.Any(ub => ub.BankId == r.BankId && ub.UserId == request.CurrentUserId));

        return await q.OrderByDescending(r => r.StatementDate).ThenByDescending(r => r.Id)
            .Select(r => new BankReconciliationDto
            {
                Id = r.Id,
                BankId = r.BankId,
                BankName = r.Bank.NameAr,
                BankAccountCode = r.Bank.Account.AccountCode,
                StatementDate = r.StatementDate,
                StatementEndingBalance = r.StatementEndingBalance,
                BookBalance = r.BookBalance,
                ClearedBalance = r.ClearedBalance,
                BankChargesAmount = r.BankChargesAmount,
                BankInterestAmount = r.BankInterestAmount,
                Notes = r.Notes,
                Status = r.Status,
                AdjustmentJournalEntryId = r.AdjustmentJournalEntryId,
                Lines = r.Lines.Select(l => new BankReconciliationLineDto
                {
                    Id = l.Id,
                    JournalEntryLineId = l.JournalEntryLineId,
                    TransactionDate = l.TransactionDate,
                    EntryNumber = l.EntryNumber,
                    Description = l.Description,
                    DebitAmount = l.DebitAmount,
                    CreditAmount = l.CreditAmount,
                    IsCleared = l.IsCleared
                }).ToList()
            }).ToListAsync(cancellationToken);
    }
}

public class GetBankReconciliationByIdQuery : IRequest<BankReconciliationDto>
{
    public int Id { get; set; }
}

public class GetBankReconciliationByIdQueryHandler : IRequestHandler<GetBankReconciliationByIdQuery, BankReconciliationDto>
{
    private readonly IERPDbContext _context;
    public GetBankReconciliationByIdQueryHandler(IERPDbContext context) => _context = context;

    public async Task<BankReconciliationDto> Handle(GetBankReconciliationByIdQuery request, CancellationToken cancellationToken)
    {
        var r = await _context.BankReconciliations
            .AsNoTracking()
            .Include(x => x.Bank).ThenInclude(b => b.Account)
            .Include(x => x.Lines)
            .FirstOrDefaultAsync(x => x.Id == request.Id, cancellationToken)
            ?? throw new KeyNotFoundException("تسوية البنك غير موجودة.");

        return new BankReconciliationDto
        {
            Id = r.Id,
            BankId = r.BankId,
            BankName = r.Bank.NameAr,
            BankAccountCode = r.Bank.Account.AccountCode,
            StatementDate = r.StatementDate,
            StatementEndingBalance = r.StatementEndingBalance,
            BookBalance = r.BookBalance,
            ClearedBalance = r.ClearedBalance,
            BankChargesAmount = r.BankChargesAmount,
            BankInterestAmount = r.BankInterestAmount,
            Notes = r.Notes,
            Status = r.Status,
            AdjustmentJournalEntryId = r.AdjustmentJournalEntryId,
            Lines = r.Lines.OrderBy(l => l.TransactionDate).Select(l => new BankReconciliationLineDto
            {
                Id = l.Id,
                JournalEntryLineId = l.JournalEntryLineId,
                TransactionDate = l.TransactionDate,
                EntryNumber = l.EntryNumber,
                Description = l.Description,
                DebitAmount = l.DebitAmount,
                CreditAmount = l.CreditAmount,
                IsCleared = l.IsCleared
            }).ToList()
        };
    }
}

public class CreateBankReconciliationCommand : IRequest<int>
{
    public int BankId { get; set; }
    public DateTime StatementDate { get; set; } = DateTime.Today;
    public decimal StatementEndingBalance { get; set; }
    public string? Notes { get; set; }
}

public class CreateBankReconciliationCommandHandler : IRequestHandler<CreateBankReconciliationCommand, int>
{
    private readonly IERPDbContext _context;
    public CreateBankReconciliationCommandHandler(IERPDbContext context) => _context = context;

    public async Task<int> Handle(CreateBankReconciliationCommand request, CancellationToken cancellationToken)
    {
        var bank = await _context.Banks.Include(b => b.Account).AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == request.BankId && b.IsActive, cancellationToken)
            ?? throw new Exception("البنك غير موجود أو غير نشط.");

        var statementDate = request.StatementDate.Date;
        var toExclusive = AccountingTreeHelper.EndOfDayExclusive(statementDate);
        var excludedJeIds = await AccountingTreeHelper.GetExcludedOpeningJournalEntryIdsAsync(_context, cancellationToken);
        var baselineStart = await AccountingTreeHelper.GetOpeningBaselineStartDateAsync(_context, statementDate, cancellationToken);

        var openingMap = await AccountingTreeHelper.GetOpeningBalancesByAccountAsync(
            _context, new[] { bank.Account }, statementDate, null, cancellationToken);
        decimal bookBalance = openingMap.TryGetValue(bank.AccountId, out var ob) ? (ob.Debit - ob.Credit) : 0m;

        var postedQuery = _context.JournalEntryLines
            .AsNoTracking()
            .Include(l => l.JournalEntry)
            .Where(l => l.AccountId == bank.AccountId
                     && l.JournalEntry.Status == JournalEntryStatus.Posted
                     && !excludedJeIds.Contains(l.JournalEntryId)
                     && l.JournalEntry.EntryDate < toExclusive);

        if (baselineStart.HasValue)
            postedQuery = postedQuery.Where(l => l.JournalEntry.EntryDate >= baselineStart.Value);

        var bankLines = await postedQuery
            .OrderBy(l => l.JournalEntry.EntryDate).ThenBy(l => l.Id)
            .ToListAsync(cancellationToken);

        decimal GetDr(JournalEntryLine l) => l.BaseDebitAmount != 0 ? l.BaseDebitAmount : l.DebitAmount;
        decimal GetCr(JournalEntryLine l) => l.BaseCreditAmount != 0 ? l.BaseCreditAmount : l.CreditAmount;

        bookBalance += bankLines.Sum(l => GetDr(l) - GetCr(l));

        var alreadyClearedIds = await _context.BankReconciliationLines
            .AsNoTracking()
            .Where(rl => rl.IsCleared && rl.BankReconciliation.Status == BankReconciliationStatus.Reconciled && rl.BankReconciliation.BankId == bank.Id)
            .Select(rl => rl.JournalEntryLineId)
            .ToListAsync(cancellationToken);
        var clearedSet = alreadyClearedIds.ToHashSet();

        var rec = new BankReconciliation
        {
            BankId = bank.Id,
            StatementDate = statementDate,
            StatementEndingBalance = request.StatementEndingBalance,
            BookBalance = bookBalance,
            ClearedBalance = 0m,
            Notes = request.Notes?.Trim(),
            Status = BankReconciliationStatus.Draft,
            CreatedAt = DateTime.UtcNow,
            Lines = bankLines
                .Where(l => !clearedSet.Contains(l.Id))
                .Select(l => new BankReconciliationLine
                {
                    JournalEntryLineId = l.Id,
                    TransactionDate = l.JournalEntry.EntryDate,
                    EntryNumber = l.JournalEntry.EntryNumber,
                    Description = string.IsNullOrWhiteSpace(l.Description) ? l.JournalEntry.Description : l.Description,
                    DebitAmount = GetDr(l),
                    CreditAmount = GetCr(l),
                    IsCleared = false
                }).ToList()
        };

        _context.BankReconciliations.Add(rec);
        await _context.SaveChangesAsync(cancellationToken);
        return rec.Id;
    }
}

public class UpdateBankReconciliationCommand : IRequest<bool>
{
    public int Id { get; set; }
    public decimal StatementEndingBalance { get; set; }
    public decimal BankChargesAmount { get; set; }
    public decimal BankInterestAmount { get; set; }
    public string? Notes { get; set; }
    public List<int> ClearedLineIds { get; set; } = new();
}

public class UpdateBankReconciliationCommandHandler : IRequestHandler<UpdateBankReconciliationCommand, bool>
{
    private readonly IERPDbContext _context;
    public UpdateBankReconciliationCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(UpdateBankReconciliationCommand request, CancellationToken cancellationToken)
    {
        var rec = await _context.BankReconciliations
            .Include(r => r.Lines)
            .FirstOrDefaultAsync(r => r.Id == request.Id, cancellationToken)
            ?? throw new Exception("تسوية البنك غير موجودة.");

        if (rec.Status == BankReconciliationStatus.Reconciled)
            throw new Exception("لا يمكن تعديل تسوية بنكية معتمدة.");

        var clearedSet = request.ClearedLineIds.ToHashSet();
        foreach (var l in rec.Lines)
            l.IsCleared = clearedSet.Contains(l.Id) || clearedSet.Contains(l.JournalEntryLineId);

        rec.StatementEndingBalance = request.StatementEndingBalance;
        rec.BankChargesAmount = request.BankChargesAmount;
        rec.BankInterestAmount = request.BankInterestAmount;
        rec.Notes = request.Notes?.Trim();
        rec.ClearedBalance = rec.Lines.Where(l => l.IsCleared).Sum(l => l.DebitAmount - l.CreditAmount);
        rec.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}

public class FinalizeBankReconciliationCommand : IRequest<bool>
{
    public int Id { get; set; }
    public int? BankChargesAccountId { get; set; }
    public int? BankInterestAccountId { get; set; }
}

public class FinalizeBankReconciliationCommandHandler : IRequestHandler<FinalizeBankReconciliationCommand, bool>
{
    private readonly IERPDbContext _context;
    private readonly ICurrentUserService? _currentUserService;

    public FinalizeBankReconciliationCommandHandler(IERPDbContext context, ICurrentUserService? currentUserService = null)
    {
        _context = context;
        _currentUserService = currentUserService;
    }

    public async Task<bool> Handle(FinalizeBankReconciliationCommand request, CancellationToken cancellationToken)
    {
        var rec = await _context.BankReconciliations
            .Include(r => r.Bank)
            .Include(r => r.Lines)
            .FirstOrDefaultAsync(r => r.Id == request.Id, cancellationToken)
            ?? throw new Exception("تسوية البنك غير موجودة.");

        if (rec.Status == BankReconciliationStatus.Reconciled)
            throw new Exception("التسوية معتمدة مسبقاً.");

        decimal unclearedDeposits = rec.Lines.Where(l => !l.IsCleared).Sum(l => l.DebitAmount);
        decimal unclearedPayments = rec.Lines.Where(l => !l.IsCleared).Sum(l => l.CreditAmount);
        decimal adjustedBank = rec.StatementEndingBalance + unclearedDeposits - unclearedPayments;
        decimal adjustedBook = rec.BookBalance + rec.BankInterestAmount - rec.BankChargesAmount;

        if (Math.Abs(adjustedBank - adjustedBook) >= 0.01m)
            throw new Exception($"التسوية غير متطابقة. الفرق الحالي = {(adjustedBank - adjustedBook):N2}.");

        if (rec.BankChargesAmount > 0 || rec.BankInterestAmount > 0)
        {
            var period = await AccountingTreeHelper.GetOpenFiscalPeriodAsync(_context, rec.StatementDate, cancellationToken);
            var baseCurr = await _context.Currencies.AsNoTracking().FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken)
                ?? throw new Exception("لا توجد عملة أساسية.");
            var jeNum = await AccountingTreeHelper.GetNextJournalEntryNumberAsync(_context, cancellationToken);

            var adjJe = new JournalEntry
            {
                EntryNumber = jeNum,
                EntryDate = rec.StatementDate,
                Description = $"قيد تسوية بنكية للبنك {rec.Bank.NameAr} بتاريخ {rec.StatementDate:yyyy/MM/dd}",
                Reference = $"BREC-{rec.Id}",
                Status = JournalEntryStatus.Posted,
                PostedAt = DateTime.UtcNow,
                PostedBy = _currentUserService?.Username ?? "System",
                CreatedAt = DateTime.UtcNow,
                CurrencyId = baseCurr.Id,
                ExchangeRate = 1m,
                FiscalPeriodId = period.Id,
                Lines = new List<JournalEntryLine>()
            };

            int ord = 1;
            if (rec.BankChargesAmount > 0)
            {
                int expId = request.BankChargesAccountId
                    ?? throw new Exception("يرجى تحديد حساب مصاريف وعمولات بنكية لإثبات عمولة البنك.");
                adjJe.Lines.Add(new JournalEntryLine
                {
                    AccountId = expId, DebitAmount = rec.BankChargesAmount, BaseDebitAmount = rec.BankChargesAmount,
                    Description = "مصاريف وعمولات بنكية", LineOrder = ord++
                });
                adjJe.Lines.Add(new JournalEntryLine
                {
                    AccountId = rec.Bank.AccountId, CreditAmount = rec.BankChargesAmount, BaseCreditAmount = rec.BankChargesAmount,
                    Description = "خصم عمولة بنكية", LineOrder = ord++
                });
            }
            if (rec.BankInterestAmount > 0)
            {
                int revId = request.BankInterestAccountId
                    ?? throw new Exception("يرجى تحديد حساب فوائد/إيرادات بنكية لإثبات الفوائد الدائنة.");
                adjJe.Lines.Add(new JournalEntryLine
                {
                    AccountId = rec.Bank.AccountId, DebitAmount = rec.BankInterestAmount, BaseDebitAmount = rec.BankInterestAmount,
                    Description = "إضافة فائدة بنكية", LineOrder = ord++
                });
                adjJe.Lines.Add(new JournalEntryLine
                {
                    AccountId = revId, CreditAmount = rec.BankInterestAmount, BaseCreditAmount = rec.BankInterestAmount,
                    Description = "إيراد فوائد بنكية", LineOrder = ord++
                });
            }

            _context.JournalEntries.Add(adjJe);
            await _context.SaveChangesAsync(cancellationToken);
            rec.AdjustmentJournalEntryId = adjJe.Id;
        }

        rec.Status = BankReconciliationStatus.Reconciled;
        rec.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
