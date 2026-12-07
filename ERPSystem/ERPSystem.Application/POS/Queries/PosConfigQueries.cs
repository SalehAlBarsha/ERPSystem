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
        var dtos = new List<PosConfigDto>();

        foreach (var config in list)
        {
            dtos.Add(await PosQueriesHelper.MapToDtoAsync(_context, config, cancellationToken));
        }

        return dtos;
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
        var whNames = await context.Warehouses
            .Where(w => config.DefaultWarehouseId == w.Id)
            .Select(w => new { w.Id, w.NameAr })
            .FirstOrDefaultAsync(cancellationToken);

        var pmNames = await context.PaymentMethods
            .Where(p => config.CashPaymentMethodId == p.Id)
            .Select(p => new { p.Id, p.NameAr })
            .FirstOrDefaultAsync(cancellationToken);

        var plNames = await context.PriceLists
            .Where(p => config.DefaultPriceListId == p.Id)
            .Select(p => new { p.Id, p.NameAr })
            .FirstOrDefaultAsync(cancellationToken);

        var revAcc = config.RevenueAccountId.HasValue ? await context.Accounts.Where(a => a.Id == config.RevenueAccountId.Value).Select(a => a.AccountNameAr).FirstOrDefaultAsync(cancellationToken) : null;
        var cogsAcc = config.CostOfGoodsAccountId.HasValue ? await context.Accounts.Where(a => a.Id == config.CostOfGoodsAccountId.Value).Select(a => a.AccountNameAr).FirstOrDefaultAsync(cancellationToken) : null;
        var invAcc = config.InventoryAccountId.HasValue ? await context.Accounts.Where(a => a.Id == config.InventoryAccountId.Value).Select(a => a.AccountNameAr).FirstOrDefaultAsync(cancellationToken) : null;
        var taxAcc = config.TaxAccountId.HasValue ? await context.Accounts.Where(a => a.Id == config.TaxAccountId.Value).Select(a => a.AccountNameAr).FirstOrDefaultAsync(cancellationToken) : null;
        var discAcc = config.DiscountAccountId.HasValue ? await context.Accounts.Where(a => a.Id == config.DiscountAccountId.Value).Select(a => a.AccountNameAr).FirstOrDefaultAsync(cancellationToken) : null;
        var recAcc = config.CustomerReceivableAccountId.HasValue ? await context.Accounts.Where(a => a.Id == config.CustomerReceivableAccountId.Value).Select(a => a.AccountNameAr).FirstOrDefaultAsync(cancellationToken) : null;
        var custName = config.DefaultCustomerId.HasValue ? await context.Customers.Where(c => c.Id == config.DefaultCustomerId.Value).Select(c => c.NameAr).FirstOrDefaultAsync(cancellationToken) : null;
        var safeName = config.SafeId.HasValue ? await context.Safes.Where(s => s.Id == config.SafeId.Value).Select(s => s.NameAr).FirstOrDefaultAsync(cancellationToken) : null;
        var ccName = config.CostCenterId.HasValue ? await context.CostCenters.Where(c => c.Id == config.CostCenterId.Value).Select(c => c.NameAr).FirstOrDefaultAsync(cancellationToken) : null;
        var branchName = config.BranchId.HasValue ? await context.Branches.Where(b => b.Id == config.BranchId.Value).Select(b => b.NameAr).FirstOrDefaultAsync(cancellationToken) : null;

        var enableTaxSetting = await context.SystemSettings.FirstOrDefaultAsync(s => s.Key == "EnableTax", cancellationToken);
        var enableTax = enableTaxSetting == null || enableTaxSetting.Value == "true";

        var dto = new PosConfigDto
        {
            Id = config.Id,
            Code = config.Code,
            NameAr = config.NameAr,
            NameEn = config.NameEn,
            IsActive = config.IsActive,
            IsMaster = config.IsMaster,
            BranchId = config.BranchId,
            BranchName = branchName,
            DefaultWarehouseId = config.DefaultWarehouseId,
            DefaultWarehouseName = whNames?.NameAr ?? string.Empty,
            AllowMultipleWarehouses = config.AllowMultipleWarehouses,
            DefaultPriceListId = config.DefaultPriceListId,
            DefaultPriceListName = plNames?.NameAr ?? string.Empty,
            CashPaymentMethodId = config.CashPaymentMethodId,
            CashPaymentMethodName = pmNames?.NameAr ?? string.Empty,
            RevenueAccountId = config.RevenueAccountId,
            RevenueAccountName = revAcc ?? string.Empty,
            CostOfGoodsAccountId = config.CostOfGoodsAccountId,
            CostOfGoodsAccountName = cogsAcc ?? string.Empty,
            InventoryAccountId = config.InventoryAccountId,
            InventoryAccountName = invAcc ?? string.Empty,
            TaxAccountId = config.TaxAccountId,
            TaxAccountName = taxAcc,
            DiscountAccountId = config.DiscountAccountId,
            DiscountAccountName = discAcc,
            CustomerReceivableAccountId = config.CustomerReceivableAccountId,
            CustomerReceivableAccountName = recAcc,
            DefaultCustomerId = config.DefaultCustomerId,
            DefaultCustomerName = custName,
            SafeId = config.SafeId,
            SafeName = safeName,
            CostCenterId = config.CostCenterId,
            CostCenterName = ccName,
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

        // تعبئة طرق الدفع المرتبطة
        var allowedPmIds = config.PaymentMethods.Select(pm => pm.PaymentMethodId).ToList();
        var allowedPms = await context.PaymentMethods
            .Where(pm => allowedPmIds.Contains(pm.Id))
            .ToListAsync(cancellationToken);

        foreach (var link in config.PaymentMethods)
        {
            var pm = allowedPms.FirstOrDefault(p => p.Id == link.PaymentMethodId);
            if (pm != null)
            {
                dto.PaymentMethods.Add(new PosConfigPaymentMethodDto
                {
                    PaymentMethodId = pm.Id,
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

        // تعبئة المستودعات المرتبطة
        var allowedWhIds = config.Warehouses.Select(w => w.WarehouseId).ToList();
        var allowedWhs = await context.Warehouses
            .Where(w => allowedWhIds.Contains(w.Id))
            .ToListAsync(cancellationToken);

        foreach (var link in config.Warehouses)
        {
            var wh = allowedWhs.FirstOrDefault(w => w.Id == link.WarehouseId);
            if (wh != null)
            {
                dto.Warehouses.Add(new PosConfigWarehouseDto
                {
                    WarehouseId = wh.Id,
                    WarehouseName = wh.NameAr,
                    IsDefault = link.IsDefault
                });
            }
        }

        return dto;
    }
}
