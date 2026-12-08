using ERPSystem.Application.Accounting.Services;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.Budgets;

public class BudgetLineInput
{
    public int AccountId { get; set; }
    public int? CostCenterId { get; set; }
    public int PeriodMonth { get; set; } // 0 = Annual, 1..12 = Month
    public decimal AllocatedAmount { get; set; }
    public string? Notes { get; set; }
}

public class BudgetLineDto
{
    public int Id { get; set; }
    public int AccountId { get; set; }
    public string AccountCode { get; set; } = string.Empty;
    public string AccountNameAr { get; set; } = string.Empty;
    public int? CostCenterId { get; set; }
    public string? CostCenterName { get; set; }
    public int PeriodMonth { get; set; }
    public decimal AllocatedAmount { get; set; }
    public string? Notes { get; set; }
}

public class BudgetDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int FiscalYearId { get; set; }
    public string FiscalYearName { get; set; } = string.Empty;
    public int? CostCenterId { get; set; }
    public string? CostCenterName { get; set; }
    public BudgetStatus Status { get; set; }
    public string? Notes { get; set; }
    public decimal TotalAllocated { get; set; }
    public List<BudgetLineDto> Lines { get; set; } = new();
}

public class BudgetVarianceRow
{
    public int AccountId { get; set; }
    public string AccountCode { get; set; } = string.Empty;
    public string AccountNameAr { get; set; } = string.Empty;
    public AccountType AccountType { get; set; }
    public int? CostCenterId { get; set; }
    public string? CostCenterName { get; set; }
    public int PeriodMonth { get; set; }
    public decimal BudgetedAmount { get; set; }
    public decimal ActualAmount { get; set; }
    public decimal VarianceAmount { get; set; }
    public decimal UtilizationPercentage => BudgetedAmount != 0 ? Math.Round((ActualAmount / BudgetedAmount) * 100m, 2) : 0m;
}

public class BudgetVarianceResult
{
    public int BudgetId { get; set; }
    public string BudgetName { get; set; } = string.Empty;
    public string FiscalYearName { get; set; } = string.Empty;
    public decimal TotalBudgeted { get; set; }
    public decimal TotalActual { get; set; }
    public decimal TotalVariance { get; set; }
    public List<BudgetVarianceRow> Rows { get; set; } = new();
}

public class GetBudgetsQuery : IRequest<List<BudgetDto>>
{
    public int? FiscalYearId { get; set; }
}

public class GetBudgetsQueryHandler : IRequestHandler<GetBudgetsQuery, List<BudgetDto>>
{
    private readonly IERPDbContext _context;
    public GetBudgetsQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<BudgetDto>> Handle(GetBudgetsQuery request, CancellationToken cancellationToken)
    {
        var q = _context.Budgets
            .AsNoTracking()
            .Include(b => b.FiscalYear)
            .Include(b => b.CostCenter)
            .Include(b => b.Lines).ThenInclude(l => l.Account)
            .Include(b => b.Lines).ThenInclude(l => l.CostCenter)
            .AsQueryable();

        if (request.FiscalYearId.HasValue) q = q.Where(b => b.FiscalYearId == request.FiscalYearId.Value);

        return await q.OrderByDescending(b => b.Id).Select(b => new BudgetDto
        {
            Id = b.Id,
            Name = b.Name,
            FiscalYearId = b.FiscalYearId,
            FiscalYearName = b.FiscalYear.YearName,
            CostCenterId = b.CostCenterId,
            CostCenterName = b.CostCenter != null ? b.CostCenter.NameAr : null,
            Status = b.Status,
            Notes = b.Notes,
            TotalAllocated = b.Lines.Sum(l => l.AllocatedAmount),
            Lines = b.Lines.Select(l => new BudgetLineDto
            {
                Id = l.Id,
                AccountId = l.AccountId,
                AccountCode = l.Account.AccountCode,
                AccountNameAr = l.Account.AccountNameAr,
                CostCenterId = l.CostCenterId,
                CostCenterName = l.CostCenter != null ? l.CostCenter.NameAr : null,
                PeriodMonth = l.PeriodMonth,
                AllocatedAmount = l.AllocatedAmount,
                Notes = l.Notes
            }).ToList()
        }).ToListAsync(cancellationToken);
    }
}

public class CreateBudgetCommand : IRequest<int>
{
    public string Name { get; set; } = string.Empty;
    public int FiscalYearId { get; set; }
    public int? CostCenterId { get; set; }
    public string? Notes { get; set; }
    public bool ApproveImmediately { get; set; }
    public List<BudgetLineInput> Lines { get; set; } = new();
}

public class CreateBudgetCommandHandler : IRequestHandler<CreateBudgetCommand, int>
{
    private readonly IERPDbContext _context;
    public CreateBudgetCommandHandler(IERPDbContext context) => _context = context;

    public async Task<int> Handle(CreateBudgetCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            throw new Exception("اسم الموازنة مطلوب.");
        if (!request.Lines.Any())
            throw new Exception("يجب إضافة بند واحد على الأقل للموازنة.");

        var fy = await _context.FiscalYears.AsNoTracking().FirstOrDefaultAsync(y => y.Id == request.FiscalYearId, cancellationToken)
            ?? throw new Exception("السنة المالية غير موجودة.");

        foreach (var l in request.Lines)
        {
            if (l.PeriodMonth < 0 || l.PeriodMonth > 12)
                throw new Exception("رقم الشهر يجب أن يكون بين 1 و 12 (أو 0 للموازنة السنوية).");
            if (l.AllocatedAmount < 0)
                throw new Exception("مبلغ الموازنة لا يمكن أن يكون سالباً.");
        }

        var budget = new Budget
        {
            Name = request.Name.Trim(),
            FiscalYearId = fy.Id,
            CostCenterId = request.CostCenterId,
            Status = request.ApproveImmediately ? BudgetStatus.Approved : BudgetStatus.Draft,
            Notes = request.Notes?.Trim(),
            CreatedAt = DateTime.UtcNow,
            Lines = request.Lines.Select(l => new BudgetLine
            {
                AccountId = l.AccountId,
                CostCenterId = l.CostCenterId ?? request.CostCenterId,
                PeriodMonth = l.PeriodMonth,
                AllocatedAmount = l.AllocatedAmount,
                Notes = l.Notes?.Trim()
            }).ToList()
        };

        _context.Budgets.Add(budget);
        await _context.SaveChangesAsync(cancellationToken);
        return budget.Id;
    }
}

public class ApproveBudgetCommand : IRequest<bool>
{
    public int Id { get; set; }
}

public class ApproveBudgetCommandHandler : IRequestHandler<ApproveBudgetCommand, bool>
{
    private readonly IERPDbContext _context;
    public ApproveBudgetCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(ApproveBudgetCommand request, CancellationToken cancellationToken)
    {
        var b = await _context.Budgets.FirstOrDefaultAsync(x => x.Id == request.Id, cancellationToken)
            ?? throw new Exception("الموازنة غير موجودة.");
        b.Status = BudgetStatus.Approved;
        b.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}

public class GetBudgetVarianceQuery : IRequest<BudgetVarianceResult>
{
    public int BudgetId { get; set; }
}

public class GetBudgetVarianceQueryHandler : IRequestHandler<GetBudgetVarianceQuery, BudgetVarianceResult>
{
    private readonly IERPDbContext _context;
    public GetBudgetVarianceQueryHandler(IERPDbContext context) => _context = context;

    public async Task<BudgetVarianceResult> Handle(GetBudgetVarianceQuery request, CancellationToken cancellationToken)
    {
        var budget = await _context.Budgets
            .AsNoTracking()
            .Include(b => b.FiscalYear)
            .Include(b => b.Lines).ThenInclude(l => l.Account)
            .Include(b => b.Lines).ThenInclude(l => l.CostCenter)
            .FirstOrDefaultAsync(b => b.Id == request.BudgetId, cancellationToken)
            ?? throw new Exception("الموازنة غير موجودة.");

        var accIds = budget.Lines.Select(l => l.AccountId).Distinct().ToList();
        var excludedJeIds = await AccountingTreeHelper.GetExcludedOpeningJournalEntryIdsAsync(_context, cancellationToken);
        var fromDate = budget.FiscalYear.StartDate.Date;
        var toExclusive = AccountingTreeHelper.EndOfDayExclusive(budget.FiscalYear.EndDate);

        var actualLines = await _context.JournalEntryLines
            .AsNoTracking()
            .Where(l => accIds.Contains(l.AccountId)
                     && l.JournalEntry.Status == JournalEntryStatus.Posted
                     && !excludedJeIds.Contains(l.JournalEntryId)
                     && l.JournalEntry.EntryDate >= fromDate
                     && l.JournalEntry.EntryDate < toExclusive)
            .Select(l => new
            {
                l.AccountId,
                l.CostCenterId,
                Month = l.JournalEntry.EntryDate.Month,
                Debit = l.BaseDebitAmount != 0 ? l.BaseDebitAmount : l.DebitAmount,
                Credit = l.BaseCreditAmount != 0 ? l.BaseCreditAmount : l.CreditAmount
            })
            .ToListAsync(cancellationToken);

        var rows = new List<BudgetVarianceRow>();
        foreach (var bl in budget.Lines)
        {
            var matched = actualLines.Where(a =>
                a.AccountId == bl.AccountId
                && (!bl.CostCenterId.HasValue || a.CostCenterId == bl.CostCenterId.Value)
                && (bl.PeriodMonth == 0 || a.Month == bl.PeriodMonth));

            bool isCreditNormal = bl.Account.AccountNature == AccountNature.Credit;
            decimal actual = matched.Sum(a => isCreditNormal ? (a.Credit - a.Debit) : (a.Debit - a.Credit));
            // For Revenue (credit-normal): Positive variance if Actual >= Budgeted; for Expense: Positive if Budgeted >= Actual (under budget)
            decimal variance = isCreditNormal ? (actual - bl.AllocatedAmount) : (bl.AllocatedAmount - actual);

            rows.Add(new BudgetVarianceRow
            {
                AccountId = bl.AccountId,
                AccountCode = bl.Account.AccountCode,
                AccountNameAr = bl.Account.AccountNameAr,
                AccountType = bl.Account.AccountType,
                CostCenterId = bl.CostCenterId,
                CostCenterName = bl.CostCenter?.NameAr,
                PeriodMonth = bl.PeriodMonth,
                BudgetedAmount = bl.AllocatedAmount,
                ActualAmount = actual,
                VarianceAmount = variance
            });
        }

        return new BudgetVarianceResult
        {
            BudgetId = budget.Id,
            BudgetName = budget.Name,
            FiscalYearName = budget.FiscalYear.YearName,
            TotalBudgeted = rows.Sum(r => r.BudgetedAmount),
            TotalActual = rows.Sum(r => r.ActualAmount),
            TotalVariance = rows.Sum(r => r.VarianceAmount),
            Rows = rows.OrderBy(r => r.AccountCode).ThenBy(r => r.PeriodMonth).ToList()
        };
    }
}
