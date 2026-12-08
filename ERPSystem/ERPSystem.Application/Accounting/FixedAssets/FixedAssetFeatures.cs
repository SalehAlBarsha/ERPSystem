using ERPSystem.Application.Accounting.Services;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.FixedAssets;

public class FixedAssetCategoryDto
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string? NameEn { get; set; }
    public int AssetAccountId { get; set; }
    public string AssetAccountName { get; set; } = string.Empty;
    public int AccumulatedDepreciationAccountId { get; set; }
    public string AccumulatedDepreciationAccountName { get; set; } = string.Empty;
    public int DepreciationExpenseAccountId { get; set; }
    public string DepreciationExpenseAccountName { get; set; } = string.Empty;
    public int DefaultUsefulLifeMonths { get; set; }
    public bool IsActive { get; set; }
}

public class FixedAssetDto
{
    public int Id { get; set; }
    public string AssetCode { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string? NameEn { get; set; }
    public int CategoryId { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public int? CostCenterId { get; set; }
    public string? CostCenterName { get; set; }
    public DateTime PurchaseDate { get; set; }
    public DateTime DepreciationStartDate { get; set; }
    public decimal PurchaseCost { get; set; }
    public decimal SalvageValue { get; set; }
    public int UsefulLifeMonths { get; set; }
    public decimal AccumulatedDepreciation { get; set; }
    public decimal NetBookValue => PurchaseCost - AccumulatedDepreciation;
    public DateTime? LastDepreciationDate { get; set; }
    public AssetStatus Status { get; set; }
    public string? SerialNumber { get; set; }
    public string? Notes { get; set; }
}

public class DepreciationRunResult
{
    public int? JournalEntryId { get; set; }
    public string? EntryNumber { get; set; }
    public int AssetsDepreciatedCount { get; set; }
    public decimal TotalDepreciationAmount { get; set; }
    public string Message { get; set; } = string.Empty;
}

public class GetFixedAssetCategoriesQuery : IRequest<List<FixedAssetCategoryDto>> { }

public class GetFixedAssetCategoriesQueryHandler : IRequestHandler<GetFixedAssetCategoriesQuery, List<FixedAssetCategoryDto>>
{
    private readonly IERPDbContext _context;
    public GetFixedAssetCategoriesQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<FixedAssetCategoryDto>> Handle(GetFixedAssetCategoriesQuery request, CancellationToken cancellationToken)
    {
        return await _context.FixedAssetCategories
            .AsNoTracking()
            .Include(c => c.AssetAccount)
            .Include(c => c.AccumulatedDepreciationAccount)
            .Include(c => c.DepreciationExpenseAccount)
            .OrderBy(c => c.Code)
            .Select(c => new FixedAssetCategoryDto
            {
                Id = c.Id,
                Code = c.Code,
                NameAr = c.NameAr,
                NameEn = c.NameEn,
                AssetAccountId = c.AssetAccountId,
                AssetAccountName = $"{c.AssetAccount.AccountCode} - {c.AssetAccount.AccountNameAr}",
                AccumulatedDepreciationAccountId = c.AccumulatedDepreciationAccountId,
                AccumulatedDepreciationAccountName = $"{c.AccumulatedDepreciationAccount.AccountCode} - {c.AccumulatedDepreciationAccount.AccountNameAr}",
                DepreciationExpenseAccountId = c.DepreciationExpenseAccountId,
                DepreciationExpenseAccountName = $"{c.DepreciationExpenseAccount.AccountCode} - {c.DepreciationExpenseAccount.AccountNameAr}",
                DefaultUsefulLifeMonths = c.DefaultUsefulLifeMonths,
                IsActive = c.IsActive
            }).ToListAsync(cancellationToken);
    }
}

public class CreateFixedAssetCategoryCommand : IRequest<int>
{
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string? NameEn { get; set; }
    public int AssetAccountId { get; set; }
    public int AccumulatedDepreciationAccountId { get; set; }
    public int DepreciationExpenseAccountId { get; set; }
    public int DefaultUsefulLifeMonths { get; set; } = 60;
}

public class CreateFixedAssetCategoryCommandHandler : IRequestHandler<CreateFixedAssetCategoryCommand, int>
{
    private readonly IERPDbContext _context;
    public CreateFixedAssetCategoryCommandHandler(IERPDbContext context) => _context = context;

    public async Task<int> Handle(CreateFixedAssetCategoryCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Code) || string.IsNullOrWhiteSpace(request.NameAr))
            throw new Exception("رمز واسم فئة الأصل مطلوبان.");
        if (request.DefaultUsefulLifeMonths <= 0)
            throw new Exception("العمر الإنتاجي الافتراضي بالأشهر يجب أن يكون أكبر من صفر.");

        if (await _context.FixedAssetCategories.AnyAsync(c => c.Code == request.Code.Trim(), cancellationToken))
            throw new Exception($"رمز الفئة '{request.Code}' موجود مسبقاً.");

        var cat = new FixedAssetCategory
        {
            Code = request.Code.Trim(),
            NameAr = request.NameAr.Trim(),
            NameEn = request.NameEn?.Trim(),
            AssetAccountId = request.AssetAccountId,
            AccumulatedDepreciationAccountId = request.AccumulatedDepreciationAccountId,
            DepreciationExpenseAccountId = request.DepreciationExpenseAccountId,
            DefaultUsefulLifeMonths = request.DefaultUsefulLifeMonths,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        _context.FixedAssetCategories.Add(cat);
        await _context.SaveChangesAsync(cancellationToken);
        return cat.Id;
    }
}

public class GetFixedAssetsQuery : IRequest<List<FixedAssetDto>>
{
    public int? CategoryId { get; set; }
    public AssetStatus? Status { get; set; }
}

public class GetFixedAssetsQueryHandler : IRequestHandler<GetFixedAssetsQuery, List<FixedAssetDto>>
{
    private readonly IERPDbContext _context;
    public GetFixedAssetsQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<FixedAssetDto>> Handle(GetFixedAssetsQuery request, CancellationToken cancellationToken)
    {
        var q = _context.FixedAssets
            .AsNoTracking()
            .Include(a => a.Category)
            .Include(a => a.CostCenter)
            .AsQueryable();

        if (request.CategoryId.HasValue) q = q.Where(a => a.CategoryId == request.CategoryId.Value);
        if (request.Status.HasValue) q = q.Where(a => a.Status == request.Status.Value);

        return await q.OrderBy(a => a.AssetCode).Select(a => new FixedAssetDto
        {
            Id = a.Id,
            AssetCode = a.AssetCode,
            NameAr = a.NameAr,
            NameEn = a.NameEn,
            CategoryId = a.CategoryId,
            CategoryName = a.Category.NameAr,
            CostCenterId = a.CostCenterId,
            CostCenterName = a.CostCenter != null ? a.CostCenter.NameAr : null,
            PurchaseDate = a.PurchaseDate,
            DepreciationStartDate = a.DepreciationStartDate,
            PurchaseCost = a.PurchaseCost,
            SalvageValue = a.SalvageValue,
            UsefulLifeMonths = a.UsefulLifeMonths,
            AccumulatedDepreciation = a.AccumulatedDepreciation,
            LastDepreciationDate = a.LastDepreciationDate,
            Status = a.Status,
            SerialNumber = a.SerialNumber,
            Notes = a.Notes
        }).ToListAsync(cancellationToken);
    }
}

public class CreateFixedAssetCommand : IRequest<int>
{
    public string AssetCode { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string? NameEn { get; set; }
    public int CategoryId { get; set; }
    public int? CostCenterId { get; set; }
    public DateTime PurchaseDate { get; set; } = DateTime.Today;
    public DateTime? DepreciationStartDate { get; set; }
    public decimal PurchaseCost { get; set; }
    public decimal SalvageValue { get; set; }
    public int? UsefulLifeMonths { get; set; }
    public string? SerialNumber { get; set; }
    public string? Notes { get; set; }
    public bool CreateAcquisitionEntry { get; set; } = false;
    public int? CreditAccountId { get; set; }
}

public class CreateFixedAssetCommandHandler : IRequestHandler<CreateFixedAssetCommand, int>
{
    private readonly IERPDbContext _context;
    private readonly ICurrentUserService? _currentUserService;

    public CreateFixedAssetCommandHandler(IERPDbContext context, ICurrentUserService? currentUserService = null)
    {
        _context = context;
        _currentUserService = currentUserService;
    }

    public async Task<int> Handle(CreateFixedAssetCommand request, CancellationToken cancellationToken)
    {
        var category = await _context.FixedAssetCategories.AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == request.CategoryId, cancellationToken)
            ?? throw new Exception("فئة الأصل غير موجودة.");

        if (string.IsNullOrWhiteSpace(request.AssetCode) || string.IsNullOrWhiteSpace(request.NameAr))
            throw new Exception("رمز الأصل واسمه مطلوبان.");
        if (request.PurchaseCost <= 0 || request.SalvageValue < 0 || request.SalvageValue >= request.PurchaseCost)
            throw new Exception("تكلفة الأصل وقيمة الخردة غير صالحتين.");

        if (await _context.FixedAssets.AnyAsync(a => a.AssetCode == request.AssetCode.Trim(), cancellationToken))
            throw new Exception($"رمز الأصل '{request.AssetCode}' موجود مسبقاً.");

        int life = request.UsefulLifeMonths ?? category.DefaultUsefulLifeMonths;
        if (life <= 0) throw new Exception("العمر الإنتاجي يجب أن يكون أكبر من صفر.");

        var asset = new FixedAsset
        {
            AssetCode = request.AssetCode.Trim(),
            NameAr = request.NameAr.Trim(),
            NameEn = request.NameEn?.Trim(),
            CategoryId = category.Id,
            CostCenterId = request.CostCenterId,
            PurchaseDate = request.PurchaseDate.Date,
            DepreciationStartDate = (request.DepreciationStartDate ?? request.PurchaseDate).Date,
            PurchaseCost = request.PurchaseCost,
            SalvageValue = request.SalvageValue,
            UsefulLifeMonths = life,
            AccumulatedDepreciation = 0m,
            Status = AssetStatus.Active,
            SerialNumber = request.SerialNumber?.Trim(),
            Notes = request.Notes?.Trim(),
            CreatedAt = DateTime.UtcNow
        };
        _context.FixedAssets.Add(asset);

        if (request.CreateAcquisitionEntry)
        {
            int creditAccId = request.CreditAccountId
                ?? throw new Exception("يرجى تحديد الحساب الدائن (صندوق/بنك/مورد) لإنشاء قيد إثبات الأصل.");
            var period = await AccountingTreeHelper.GetOpenFiscalPeriodAsync(_context, asset.PurchaseDate, cancellationToken);
            var baseCurr = await _context.Currencies.AsNoTracking().FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken)
                ?? throw new Exception("لا توجد عملة أساسية.");
            var je = new JournalEntry
            {
                EntryNumber = await AccountingTreeHelper.GetNextJournalEntryNumberAsync(_context, cancellationToken),
                EntryDate = asset.PurchaseDate,
                Description = $"إثبات شراء أصل ثابت: {asset.AssetCode} - {asset.NameAr}",
                Reference = asset.AssetCode,
                Status = JournalEntryStatus.Posted,
                PostedAt = DateTime.UtcNow,
                PostedBy = _currentUserService?.Username ?? "System",
                CreatedAt = DateTime.UtcNow,
                CurrencyId = baseCurr.Id,
                ExchangeRate = 1m,
                FiscalPeriodId = period.Id,
                Lines = new List<JournalEntryLine>
                {
                    new() { AccountId = category.AssetAccountId, DebitAmount = asset.PurchaseCost, BaseDebitAmount = asset.PurchaseCost, CostCenterId = asset.CostCenterId, Description = asset.NameAr, LineOrder = 1 },
                    new() { AccountId = creditAccId, CreditAmount = asset.PurchaseCost, BaseCreditAmount = asset.PurchaseCost, Description = $"مقابل شراء {asset.NameAr}", LineOrder = 2 }
                }
            };
            _context.JournalEntries.Add(je);
        }

        await _context.SaveChangesAsync(cancellationToken);
        return asset.Id;
    }
}

public class RunMonthlyDepreciationCommand : IRequest<DepreciationRunResult>
{
    public int Year { get; set; } = DateTime.Today.Year;
    public int Month { get; set; } = DateTime.Today.Month;
    public bool PostEntry { get; set; } = true;
}

public class RunMonthlyDepreciationCommandHandler : IRequestHandler<RunMonthlyDepreciationCommand, DepreciationRunResult>
{
    private readonly IERPDbContext _context;
    private readonly ICurrentUserService? _currentUserService;

    public RunMonthlyDepreciationCommandHandler(IERPDbContext context, ICurrentUserService? currentUserService = null)
    {
        _context = context;
        _currentUserService = currentUserService;
    }

    public async Task<DepreciationRunResult> Handle(RunMonthlyDepreciationCommand request, CancellationToken cancellationToken)
    {
        if (request.Month < 1 || request.Month > 12)
            throw new Exception("الشهر غير صالح.");

        var depDate = new DateTime(request.Year, request.Month, DateTime.DaysInMonth(request.Year, request.Month));
        var period = await AccountingTreeHelper.GetOpenFiscalPeriodAsync(_context, depDate, cancellationToken);
        var baseCurr = await _context.Currencies.AsNoTracking().FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken)
            ?? throw new Exception("لا توجد عملة أساسية.");

        var activeAssets = await _context.FixedAssets
            .Include(a => a.Category)
            .Where(a => a.Status == AssetStatus.Active && a.DepreciationStartDate <= depDate)
            .ToListAsync(cancellationToken);

        var alreadyRunAssetIds = await _context.AssetDepreciationEntries
            .AsNoTracking()
            .Where(d => d.PeriodYear == request.Year && d.PeriodMonth == request.Month)
            .Select(d => d.FixedAssetId)
            .ToListAsync(cancellationToken);
        var alreadyRunSet = alreadyRunAssetIds.ToHashSet();

        var toDepreciate = new List<(FixedAsset Asset, decimal Amount)>();
        foreach (var asset in activeAssets)
        {
            if (alreadyRunSet.Contains(asset.Id)) continue;
            decimal depreciableTotal = asset.PurchaseCost - asset.SalvageValue;
            decimal remaining = depreciableTotal - asset.AccumulatedDepreciation;
            if (remaining <= 0.01m) continue;

            decimal monthly = Math.Round(depreciableTotal / asset.UsefulLifeMonths, 2, MidpointRounding.AwayFromZero);
            decimal amount = Math.Min(monthly, remaining);
            if (amount <= 0) continue;

            toDepreciate.Add((asset, amount));
        }

        if (!toDepreciate.Any())
        {
            return new DepreciationRunResult
            {
                Message = $"لا توجد أصول مستحقة للإهلاك لشهر {request.Year}/{request.Month:D2}."
            };
        }

        var je = new JournalEntry
        {
            EntryNumber = await AccountingTreeHelper.GetNextJournalEntryNumberAsync(_context, cancellationToken),
            EntryDate = depDate,
            Description = $"إهلاك الأصول الثابتة الشهري - {request.Year}/{request.Month:D2}",
            Reference = $"DEP-{request.Year}{request.Month:D2}",
            Status = request.PostEntry ? JournalEntryStatus.Posted : JournalEntryStatus.Draft,
            PostedAt = request.PostEntry ? DateTime.UtcNow : null,
            PostedBy = request.PostEntry ? (_currentUserService?.Username ?? "System") : null,
            CreatedAt = DateTime.UtcNow,
            CurrencyId = baseCurr.Id,
            ExchangeRate = 1m,
            FiscalPeriodId = period.Id,
            Lines = new List<JournalEntryLine>()
        };

        int lineOrder = 1;
        foreach (var item in toDepreciate)
        {
            je.Lines.Add(new JournalEntryLine
            {
                AccountId = item.Asset.Category.DepreciationExpenseAccountId,
                CostCenterId = item.Asset.CostCenterId,
                DebitAmount = item.Amount,
                BaseDebitAmount = item.Amount,
                Description = $"مصروف إهلاك {item.Asset.AssetCode} - {item.Asset.NameAr}",
                LineOrder = lineOrder++
            });
            je.Lines.Add(new JournalEntryLine
            {
                AccountId = item.Asset.Category.AccumulatedDepreciationAccountId,
                CostCenterId = item.Asset.CostCenterId,
                CreditAmount = item.Amount,
                BaseCreditAmount = item.Amount,
                Description = $"مجمع إهلاك {item.Asset.AssetCode} - {item.Asset.NameAr}",
                LineOrder = lineOrder++
            });
        }

        _context.JournalEntries.Add(je);
        await _context.SaveChangesAsync(cancellationToken);

        foreach (var item in toDepreciate)
        {
            _context.AssetDepreciationEntries.Add(new AssetDepreciationEntry
            {
                FixedAssetId = item.Asset.Id,
                PeriodYear = request.Year,
                PeriodMonth = request.Month,
                DepreciationDate = depDate,
                Amount = item.Amount,
                JournalEntryId = je.Id,
                CreatedAt = DateTime.UtcNow
            });

            item.Asset.AccumulatedDepreciation += item.Amount;
            item.Asset.LastDepreciationDate = depDate;
            if (item.Asset.AccumulatedDepreciation >= (item.Asset.PurchaseCost - item.Asset.SalvageValue) - 0.01m)
                item.Asset.Status = AssetStatus.FullyDepreciated;
            item.Asset.UpdatedAt = DateTime.UtcNow;
        }

        await _context.SaveChangesAsync(cancellationToken);

        decimal totalDep = toDepreciate.Sum(x => x.Amount);
        return new DepreciationRunResult
        {
            JournalEntryId = je.Id,
            EntryNumber = je.EntryNumber,
            AssetsDepreciatedCount = toDepreciate.Count,
            TotalDepreciationAmount = totalDep,
            Message = $"تم احتساب وإثبات إهلاك {toDepreciate.Count} أصل بقيمة إجمالية {totalDep:N2} (القيد: {je.EntryNumber})."
        };
    }
}

public class DisposeFixedAssetCommand : IRequest<int>
{
    public int FixedAssetId { get; set; }
    public DateTime DisposalDate { get; set; } = DateTime.Today;
    public decimal ProceedsAmount { get; set; }
    public int? ProceedsAccountId { get; set; }
    public int GainLossAccountId { get; set; }
}

public class DisposeFixedAssetCommandHandler : IRequestHandler<DisposeFixedAssetCommand, int>
{
    private readonly IERPDbContext _context;
    private readonly ICurrentUserService? _currentUserService;

    public DisposeFixedAssetCommandHandler(IERPDbContext context, ICurrentUserService? currentUserService = null)
    {
        _context = context;
        _currentUserService = currentUserService;
    }

    public async Task<int> Handle(DisposeFixedAssetCommand request, CancellationToken cancellationToken)
    {
        var asset = await _context.FixedAssets
            .Include(a => a.Category)
            .FirstOrDefaultAsync(a => a.Id == request.FixedAssetId, cancellationToken)
            ?? throw new Exception("الأصل الثابت غير موجود.");

        if (asset.Status == AssetStatus.Disposed)
            throw new Exception("الأصل مستبعد مسبقاً.");

        var period = await AccountingTreeHelper.GetOpenFiscalPeriodAsync(_context, request.DisposalDate, cancellationToken);
        var baseCurr = await _context.Currencies.AsNoTracking().FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken)
            ?? throw new Exception("لا توجد عملة أساسية.");

        decimal nbv = asset.PurchaseCost - asset.AccumulatedDepreciation;
        decimal gainOrLoss = request.ProceedsAmount - nbv;

        var je = new JournalEntry
        {
            EntryNumber = await AccountingTreeHelper.GetNextJournalEntryNumberAsync(_context, cancellationToken),
            EntryDate = request.DisposalDate.Date,
            Description = $"استبعاد / بيع أصل ثابت: {asset.AssetCode} - {asset.NameAr}",
            Reference = $"DISP-{asset.AssetCode}",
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
        if (asset.AccumulatedDepreciation > 0)
        {
            je.Lines.Add(new JournalEntryLine
            {
                AccountId = asset.Category.AccumulatedDepreciationAccountId,
                DebitAmount = asset.AccumulatedDepreciation,
                BaseDebitAmount = asset.AccumulatedDepreciation,
                Description = $"إقفال مجمع إهلاك {asset.AssetCode}",
                LineOrder = ord++
            });
        }
        if (request.ProceedsAmount > 0)
        {
            int procAcc = request.ProceedsAccountId
                ?? throw new Exception("يرجى تحديد حساب تحصيل قيمة بيع الأصل.");
            je.Lines.Add(new JournalEntryLine
            {
                AccountId = procAcc,
                DebitAmount = request.ProceedsAmount,
                BaseDebitAmount = request.ProceedsAmount,
                Description = $"متحصلات بيع الأصل {asset.AssetCode}",
                LineOrder = ord++
            });
        }
        je.Lines.Add(new JournalEntryLine
        {
            AccountId = asset.Category.AssetAccountId,
            CreditAmount = asset.PurchaseCost,
            BaseCreditAmount = asset.PurchaseCost,
            Description = $"استبعاد تكلفة الأصل {asset.AssetCode}",
            LineOrder = ord++
        });
        if (Math.Abs(gainOrLoss) >= 0.01m)
        {
            je.Lines.Add(new JournalEntryLine
            {
                AccountId = request.GainLossAccountId,
                DebitAmount = gainOrLoss < 0 ? Math.Abs(gainOrLoss) : 0m,
                CreditAmount = gainOrLoss > 0 ? gainOrLoss : 0m,
                BaseDebitAmount = gainOrLoss < 0 ? Math.Abs(gainOrLoss) : 0m,
                BaseCreditAmount = gainOrLoss > 0 ? gainOrLoss : 0m,
                Description = gainOrLoss >= 0 ? $"أرباح بيع الأصل {asset.AssetCode}" : $"خسائر استبعاد الأصل {asset.AssetCode}",
                LineOrder = ord++
            });
        }

        _context.JournalEntries.Add(je);
        asset.Status = AssetStatus.Disposed;
        asset.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);
        return je.Id;
    }
}
