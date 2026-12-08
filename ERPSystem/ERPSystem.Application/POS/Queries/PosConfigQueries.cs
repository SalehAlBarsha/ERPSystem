using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.POS.DTOs;
using ERPSystem.Application.System.Services;
using ERPSystem.Domain.POS.Entities;
using ERPSystem.Domain.POS.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.POS.Queries;

// ========================================================
// 1. استعلام جلب نقطة بيع محددة بالمعرف
// ========================================================
public class GetPosConfigQuery : IRequest<PosConfigDto?>
{
    public int Id { get; set; }
}

public class GetPosConfigQueryHandler : IRequestHandler<GetPosConfigQuery, PosConfigDto?>
{
    private readonly IERPDbContext _context;
    public GetPosConfigQueryHandler(IERPDbContext context) => _context = context;

    public async Task<PosConfigDto?> Handle(GetPosConfigQuery request, CancellationToken cancellationToken)
    {
        var config = await _context.PosConfigs
            .AsNoTracking()
            .Include(c => c.Warehouses)
            .Include(c => c.PaymentMethods).ThenInclude(pm => pm.Bank)
            .FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken);

        if (config == null) return null;

        return await PosQueriesHelper.MapToDtoAsync(_context, config, cancellationToken);
    }
}

// ========================================================
// 2. استعلام جلب كافة نقاط البيع
// ========================================================
public class GetAllPosConfigsQuery : IRequest<List<PosConfigDto>>
{
    public bool OnlyActive { get; set; } = true;
    public int? UserId { get; set; }
}

public class GetAllPosConfigsQueryHandler : IRequestHandler<GetAllPosConfigsQuery, List<PosConfigDto>>
{
    private readonly IERPDbContext _context;
    public GetAllPosConfigsQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<PosConfigDto>> Handle(GetAllPosConfigsQuery request, CancellationToken cancellationToken)
    {
        var query = _context.PosConfigs
            .AsNoTracking()
            .Include(c => c.Warehouses)
            .Include(c => c.PaymentMethods).ThenInclude(pm => pm.Bank)
            .AsQueryable();

        if (request.OnlyActive)
        {
            query = query.Where(c => c.IsActive);
        }

        var allowedBranchIds = await BranchAccessHelper.GetAllowedBranchIdsAsync(_context, request.UserId, cancellationToken);
        if (allowedBranchIds != null)
        {
            query = query.Where(c => !c.BranchId.HasValue || allowedBranchIds.Contains(c.BranchId.Value));
        }

        var list = await query.ToListAsync(cancellationToken);
        return await PosQueriesHelper.MapListToDtosAsync(_context, list, cancellationToken);
    }
}

// ========================================================
// 3. استعلام جلب الجلسة/الوردية النشطة لنقطة بيع معينة
// ========================================================
public class GetActiveSessionQuery : IRequest<PosSessionDto?>
{
    public int PosConfigId { get; set; }
    public int? UserId { get; set; }
}

public class GetActiveSessionQueryHandler : IRequestHandler<GetActiveSessionQuery, PosSessionDto?>
{
    private readonly IERPDbContext _context;
    public GetActiveSessionQueryHandler(IERPDbContext context) => _context = context;

    public async Task<PosSessionDto?> Handle(GetActiveSessionQuery request, CancellationToken cancellationToken)
    {
        var query = _context.PosSessions
            .AsNoTracking()
            .Include(s => s.PosConfig)
            .Include(s => s.OpenedByUser)
            .Include(s => s.ClosedByUser)
            .Include(s => s.JournalEntry)
            .Include(s => s.CogsJournalEntry)
            .Where(s => s.PosConfigId == request.PosConfigId && s.Status == PosSessionStatus.Open);

        if (request.UserId.HasValue)
        {
            query = query.Where(s => s.OpenedByUserId == request.UserId.Value);
        }

        var session = await query.FirstOrDefaultAsync(cancellationToken);
        if (session == null) return null;

        return new PosSessionDto
        {
            Id = session.Id,
            SessionNumber = session.SessionNumber,
            PosConfigId = session.PosConfigId,
            PosConfigName = session.PosConfig.NameAr,
            OpenedByUserId = session.OpenedByUserId,
            OpenedByUserName = session.OpenedByUser?.FullNameAr ?? session.OpenedByUser?.Username ?? string.Empty,
            ClosedByUserId = session.ClosedByUserId,
            ClosedByUserName = session.ClosedByUser?.FullNameAr ?? session.ClosedByUser?.Username,
            OpenedAt = session.OpenedAt,
            ClosedAt = session.ClosedAt,
            OpeningBalance = session.OpeningBalance,
            ClosingBalance = session.ClosingBalance,
            ExpectedBalance = session.ExpectedBalance,
            Difference = session.Difference,
            DifferenceNotes = session.DifferenceNotes,
            Status = session.Status,
            IsSynced = session.IsSynced,
            SyncedAt = session.SyncedAt,
            JournalEntryId = session.JournalEntryId,
            JournalEntryNumber = session.JournalEntry?.EntryNumber,
            CogsJournalEntryId = session.CogsJournalEntryId,
            CogsJournalEntryNumber = session.CogsJournalEntry?.EntryNumber
        };
    }
}

// ========================================================
// 4. استعلام جلب كافة الورديات/الجلسات
// ========================================================
public class GetPosSessionsQuery : IRequest<List<PosSessionDto>>
{
    public int? PosConfigId { get; set; }
    public PosSessionStatus? Status { get; set; }
    public int? UserId { get; set; }
}

public class GetPosSessionsQueryHandler : IRequestHandler<GetPosSessionsQuery, List<PosSessionDto>>
{
    private readonly IERPDbContext _context;
    public GetPosSessionsQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<PosSessionDto>> Handle(GetPosSessionsQuery request, CancellationToken cancellationToken)
    {
        var query = _context.PosSessions
            .AsNoTracking()
            .Include(s => s.PosConfig)
            .Include(s => s.OpenedByUser)
            .Include(s => s.ClosedByUser)
            .Include(s => s.JournalEntry)
            .Include(s => s.CogsJournalEntry)
            .AsQueryable();

        if (request.PosConfigId.HasValue && request.PosConfigId.Value > 0)
        {
            query = query.Where(s => s.PosConfigId == request.PosConfigId.Value);
        }

        if (request.Status.HasValue)
        {
            query = query.Where(s => s.Status == request.Status.Value);
        }

        var allowedBranchIds = await BranchAccessHelper.GetAllowedBranchIdsAsync(_context, request.UserId, cancellationToken);
        if (allowedBranchIds != null)
        {
            query = query.Where(s => !s.PosConfig.BranchId.HasValue || allowedBranchIds.Contains(s.PosConfig.BranchId.Value));
        }

        var list = await query
            .OrderByDescending(s => s.OpenedAt)
            .ToListAsync(cancellationToken);

        return list.Select(session => new PosSessionDto
        {
            Id = session.Id,
            SessionNumber = session.SessionNumber,
            PosConfigId = session.PosConfigId,
            PosConfigName = session.PosConfig.NameAr,
            OpenedByUserId = session.OpenedByUserId,
            OpenedByUserName = session.OpenedByUser?.FullNameAr ?? session.OpenedByUser?.Username ?? string.Empty,
            ClosedByUserId = session.ClosedByUserId,
            ClosedByUserName = session.ClosedByUser?.FullNameAr ?? session.ClosedByUser?.Username,
            OpenedAt = session.OpenedAt,
            ClosedAt = session.ClosedAt,
            OpeningBalance = session.OpeningBalance,
            ClosingBalance = session.ClosingBalance,
            ExpectedBalance = session.ExpectedBalance,
            Difference = session.Difference,
            DifferenceNotes = session.DifferenceNotes,
            Status = session.Status,
            IsSynced = session.IsSynced,
            SyncedAt = session.SyncedAt,
            JournalEntryId = session.JournalEntryId,
            JournalEntryNumber = session.JournalEntry?.EntryNumber,
            CogsJournalEntryId = session.CogsJournalEntryId,
            CogsJournalEntryNumber = session.CogsJournalEntry?.EntryNumber
        }).ToList();
    }
}

// ========================================================
// مساعد الاستعلامات (Helper)
// ========================================================
internal static class PosQueriesHelper
{
    public static async Task<PosConfigDto> MapToDtoAsync(IERPDbContext context, PosConfig config, CancellationToken cancellationToken)
    {
        var list = await MapListToDtosAsync(context, new List<PosConfig> { config }, cancellationToken);
        return list[0];
    }

    public static async Task<List<PosConfigDto>> MapListToDtosAsync(IERPDbContext context, List<PosConfig> configs, CancellationToken cancellationToken)
    {
        if (configs.Count == 0)
            return new List<PosConfigDto>();

        var whIds = configs.Select(c => c.DefaultWarehouseId)
            .Concat(configs.SelectMany(c => c.Warehouses.Select(w => w.WarehouseId)))
            .Distinct()
            .ToList();

        var pmIds = configs.Select(c => c.CashPaymentMethodId)
            .Concat(configs.SelectMany(c => c.PaymentMethods.Select(pm => pm.PaymentMethodId)))
            .Distinct()
            .ToList();

        var plIds = configs.Select(c => c.DefaultPriceListId).Distinct().ToList();

        var accIds = configs.SelectMany(c => new[]
        {
            c.RevenueAccountId, c.CostOfGoodsAccountId, c.InventoryAccountId,
            c.TaxAccountId, c.DiscountAccountId, c.CustomerReceivableAccountId
        })
        .Where(id => id.HasValue)
        .Select(id => id!.Value)
        .Distinct()
        .ToList();

        var custIds = configs.Where(c => c.DefaultCustomerId.HasValue).Select(c => c.DefaultCustomerId!.Value).Distinct().ToList();
        var safeIds = configs.Where(c => c.SafeId.HasValue).Select(c => c.SafeId!.Value).Distinct().ToList();
        var ccIds = configs.Where(c => c.CostCenterId.HasValue).Select(c => c.CostCenterId!.Value).Distinct().ToList();
        var branchIds = configs.Where(c => c.BranchId.HasValue).Select(c => c.BranchId!.Value).Distinct().ToList();

        var whMap = whIds.Count > 0
            ? await context.Warehouses.AsNoTracking().Where(w => whIds.Contains(w.Id)).ToDictionaryAsync(w => w.Id, w => w.NameAr, cancellationToken)
            : new Dictionary<int, string>();

        var pmMap = pmIds.Count > 0
            ? await context.PaymentMethods.AsNoTracking().Where(p => pmIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => new { p.NameAr, p.Code }, cancellationToken)
            : new();

        var plMap = plIds.Count > 0
            ? await context.PriceLists.AsNoTracking().Where(p => plIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => p.NameAr, cancellationToken)
            : new Dictionary<int, string>();

        var accMap = accIds.Count > 0
            ? await context.Accounts.AsNoTracking().Where(a => accIds.Contains(a.Id)).ToDictionaryAsync(a => a.Id, a => a.AccountNameAr, cancellationToken)
            : new Dictionary<int, string>();

        var custMap = custIds.Count > 0
            ? await context.Customers.AsNoTracking().Where(c => custIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.NameAr, cancellationToken)
            : new Dictionary<int, string>();

        var safeMap = safeIds.Count > 0
            ? await context.Safes.AsNoTracking().Where(s => safeIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.NameAr, cancellationToken)
            : new Dictionary<int, string>();

        var ccMap = ccIds.Count > 0
            ? await context.CostCenters.AsNoTracking().Where(c => ccIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.NameAr, cancellationToken)
            : new Dictionary<int, string>();

        var branchMap = branchIds.Count > 0
            ? await context.Branches.AsNoTracking().Where(b => branchIds.Contains(b.Id)).ToDictionaryAsync(b => b.Id, b => b.NameAr, cancellationToken)
            : new Dictionary<int, string>();

        var enableTaxSetting = await context.SystemSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Key == "EnableTax", cancellationToken);
        var enableTax = enableTaxSetting == null || enableTaxSetting.Value == "true";

        var dtos = new List<PosConfigDto>(configs.Count);
        foreach (var config in configs)
        {
            var dto = new PosConfigDto
            {
                Id = config.Id,
                Code = config.Code,
                NameAr = config.NameAr,
                NameEn = config.NameEn,
                IsActive = config.IsActive,
                IsMaster = config.IsMaster,
                BranchId = config.BranchId,
                BranchName = config.BranchId.HasValue && branchMap.TryGetValue(config.BranchId.Value, out var bn) ? bn : null,
                DefaultWarehouseId = config.DefaultWarehouseId,
                DefaultWarehouseName = whMap.TryGetValue(config.DefaultWarehouseId, out var dwn) ? dwn : string.Empty,
                AllowMultipleWarehouses = config.AllowMultipleWarehouses,
                DefaultPriceListId = config.DefaultPriceListId,
                DefaultPriceListName = plMap.TryGetValue(config.DefaultPriceListId, out var pln) ? pln : string.Empty,
                CashPaymentMethodId = config.CashPaymentMethodId,
                CashPaymentMethodName = pmMap.TryGetValue(config.CashPaymentMethodId, out var cpm) ? cpm.NameAr : string.Empty,
                RevenueAccountId = config.RevenueAccountId,
                RevenueAccountName = config.RevenueAccountId.HasValue && accMap.TryGetValue(config.RevenueAccountId.Value, out var ra) ? ra : string.Empty,
                CostOfGoodsAccountId = config.CostOfGoodsAccountId,
                CostOfGoodsAccountName = config.CostOfGoodsAccountId.HasValue && accMap.TryGetValue(config.CostOfGoodsAccountId.Value, out var ca) ? ca : string.Empty,
                InventoryAccountId = config.InventoryAccountId,
                InventoryAccountName = config.InventoryAccountId.HasValue && accMap.TryGetValue(config.InventoryAccountId.Value, out var ia) ? ia : string.Empty,
                TaxAccountId = config.TaxAccountId,
                TaxAccountName = config.TaxAccountId.HasValue && accMap.TryGetValue(config.TaxAccountId.Value, out var ta) ? ta : null,
                DiscountAccountId = config.DiscountAccountId,
                DiscountAccountName = config.DiscountAccountId.HasValue && accMap.TryGetValue(config.DiscountAccountId.Value, out var da) ? da : null,
                CustomerReceivableAccountId = config.CustomerReceivableAccountId,
                CustomerReceivableAccountName = config.CustomerReceivableAccountId.HasValue && accMap.TryGetValue(config.CustomerReceivableAccountId.Value, out var cra) ? cra : null,
                DefaultCustomerId = config.DefaultCustomerId,
                DefaultCustomerName = config.DefaultCustomerId.HasValue && custMap.TryGetValue(config.DefaultCustomerId.Value, out var cn) ? cn : null,
                SafeId = config.SafeId,
                SafeName = config.SafeId.HasValue && safeMap.TryGetValue(config.SafeId.Value, out var sn) ? sn : null,
                CostCenterId = config.CostCenterId,
                CostCenterName = config.CostCenterId.HasValue && ccMap.TryGetValue(config.CostCenterId.Value, out var ccn) ? ccn : null,
                EnableTax = enableTax && config.EnableTax,
                TaxRate = (enableTax && config.EnableTax) ? config.TaxRate : 0m,
                TaxInclusive = (enableTax && config.EnableTax) && config.TaxInclusive,
                RefundDaysLimit = config.RefundDaysLimit,
                CashDropThreshold = config.CashDropThreshold,
                AllowNegativeInventory = config.AllowNegativeInventory,
                AllowCreditSale = config.AllowCreditSale,
                RequireCustomerForCredit = config.RequireCustomerForCredit,
                ReceiptHeader = config.ReceiptHeader,
                ReceiptFooter = config.ReceiptFooter,
                PrinterName = config.PrinterName,
                PrinterType = config.PrinterType,
                PrinterWidth = config.PrinterWidth
            };

            foreach (var link in config.PaymentMethods)
            {
                if (pmMap.TryGetValue(link.PaymentMethodId, out var pm))
                {
                    dto.PaymentMethods.Add(new PosConfigPaymentMethodDto
                    {
                        PaymentMethodId = link.PaymentMethodId,
                        PaymentMethodName = pm.NameAr,
                        PaymentMethodCode = pm.Code,
                        IsDefault = link.IsDefault,
                        SortOrder = link.SortOrder,
                        RequiresReference = link.RequiresReference,
                        BankId = link.BankId,
                        BankName = link.Bank?.NameAr
                    });
                }
            }

            foreach (var link in config.Warehouses)
            {
                if (whMap.TryGetValue(link.WarehouseId, out var whName))
                {
                    dto.Warehouses.Add(new PosConfigWarehouseDto
                    {
                        WarehouseId = link.WarehouseId,
                        WarehouseName = whName,
                        IsDefault = link.IsDefault
                    });
                }
            }

            dtos.Add(dto);
        }

        return dtos;
    }
}
