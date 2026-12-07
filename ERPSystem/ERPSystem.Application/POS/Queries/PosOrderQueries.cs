using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.POS.DTOs;
using ERPSystem.Application.System.Services;
using ERPSystem.Domain.POS.Entities;
using ERPSystem.Domain.POS.Enums;
using ERPSystem.Domain.Inventory.Entities;
using ERPSystem.Domain.Inventory.Enums;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.POS.Queries;

// ========================================================
// 1. استعلام جلب تفاصيل فاتورة محددة
// ========================================================
public class GetOrderDetailsQuery : IRequest<PosOrderDto?>
{
    public int? Id { get; set; }
    public string? OrderNumber { get; set; }
}

public class GetOrderDetailsQueryHandler : IRequestHandler<GetOrderDetailsQuery, PosOrderDto?>
{
    private readonly IERPDbContext _context;
    public GetOrderDetailsQueryHandler(IERPDbContext context) => _context = context;

    public async Task<PosOrderDto?> Handle(GetOrderDetailsQuery request, CancellationToken cancellationToken)
    {
        var query = _context.PosOrders
            .AsNoTracking()
            .Include(o => o.Session).ThenInclude(s => s.OpenedByUser)
            .Include(o => o.Session).ThenInclude(s => s.PosConfig).ThenInclude(c => c.Branch)
            .Include(o => o.Session).ThenInclude(s => s.PosConfig).ThenInclude(c => c.DefaultWarehouse)
            .Include(o => o.Warehouse)
            .Include(o => o.Customer)
            .Include(o => o.OriginalOrder)
            .Include(o => o.Lines).ThenInclude(l => l.Item)
            .Include(o => o.Lines).ThenInclude(l => l.UnitOfMeasure)
            .Include(o => o.Payments).ThenInclude(p => p.PaymentMethod)
            .AsQueryable();

        PosOrder? order = null;
        if (request.Id.HasValue)
        {
            order = await query.FirstOrDefaultAsync(o => o.Id == request.Id.Value, cancellationToken);
        }
        else if (!string.IsNullOrEmpty(request.OrderNumber))
        {
            order = await query.FirstOrDefaultAsync(o => o.OrderNumber == request.OrderNumber, cancellationToken);
        }

        if (order == null) return null;

        return PosOrderMapper.MapToDto(order);
    }
}

// ========================================================
// 2. استعلام جلب فواتير وردية معينة
// ========================================================
public class GetSessionOrdersQuery : IRequest<List<PosOrderDto>>
{
    public int SessionId { get; set; }
}

public class GetSessionOrdersQueryHandler : IRequestHandler<GetSessionOrdersQuery, List<PosOrderDto>>
{
    private readonly IERPDbContext _context;
    public GetSessionOrdersQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<PosOrderDto>> Handle(GetSessionOrdersQuery request, CancellationToken cancellationToken)
    {
        var orders = await _context.PosOrders
            .AsNoTracking()
            .Include(o => o.Session).ThenInclude(s => s.OpenedByUser)
            .Include(o => o.Session).ThenInclude(s => s.PosConfig).ThenInclude(c => c.Branch)
            .Include(o => o.Session).ThenInclude(s => s.PosConfig).ThenInclude(c => c.DefaultWarehouse)
            .Include(o => o.Warehouse)
            .Include(o => o.Customer)
            .Include(o => o.OriginalOrder)
            .Include(o => o.Lines).ThenInclude(l => l.Item)
            .Include(o => o.Lines).ThenInclude(l => l.UnitOfMeasure)
            .Include(o => o.Payments).ThenInclude(p => p.PaymentMethod)
            .Where(o => o.SessionId == request.SessionId)
            .OrderByDescending(o => o.OrderDate)
            .ToListAsync(cancellationToken);

        return orders.Select(PosOrderMapper.MapToDto).ToList();
    }
}

// ========================================================
// 3. استعلام البحث المتقدم عن الفواتير
// ========================================================
public class SearchOrdersQuery : IRequest<List<PosOrderDto>>
{
    public int? BranchId { get; set; }
    public int? PosConfigId { get; set; }
    public int? SessionId { get; set; }
    public int? CustomerId { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public PosOrderStatus? Status { get; set; }
    public PosOrderType? Type { get; set; }
    public string? SearchTerm { get; set; } // رقم الفاتورة أو الباركود
    public bool DisableLimit { get; set; }
    public int? UserId { get; set; }
}

public class SearchOrdersQueryHandler : IRequestHandler<SearchOrdersQuery, List<PosOrderDto>>
{
    private readonly IERPDbContext _context;
    public SearchOrdersQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<PosOrderDto>> Handle(SearchOrdersQuery request, CancellationToken cancellationToken)
    {
        var query = _context.PosOrders
            .AsNoTracking()
            .Include(o => o.Session).ThenInclude(s => s.OpenedByUser)
            .Include(o => o.Session).ThenInclude(s => s.PosConfig).ThenInclude(c => c.DefaultWarehouse)
            .Include(o => o.Session).ThenInclude(s => s.PosConfig).ThenInclude(c => c.Branch)
            .Include(o => o.Warehouse)
            .Include(o => o.Customer)
            .Include(o => o.OriginalOrder)
            .Include(o => o.Lines).ThenInclude(l => l.Item)
            .Include(o => o.Lines).ThenInclude(l => l.UnitOfMeasure)
            .Include(o => o.Payments).ThenInclude(p => p.PaymentMethod)
            .AsQueryable();

        if (request.BranchId.HasValue)
            query = query.Where(o => o.Session.PosConfig.BranchId == request.BranchId.Value);

        var allowedBranchIds = await BranchAccessHelper.GetAllowedBranchIdsAsync(_context, request.UserId, cancellationToken);
        if (allowedBranchIds != null)
            query = query.Where(o => !o.Session.PosConfig.BranchId.HasValue || allowedBranchIds.Contains(o.Session.PosConfig.BranchId.Value));

        if (request.PosConfigId.HasValue)
            query = query.Where(o => o.Session.PosConfigId == request.PosConfigId.Value);

        if (request.SessionId.HasValue)
            query = query.Where(o => o.SessionId == request.SessionId.Value);

        if (request.CustomerId.HasValue)
            query = query.Where(o => o.CustomerId == request.CustomerId.Value);

        if (request.FromDate.HasValue)
            query = query.Where(o => o.OrderDate >= request.FromDate.Value);

        if (request.ToDate.HasValue)
            query = query.Where(o => o.OrderDate <= request.ToDate.Value);

        if (request.Status.HasValue)
            query = query.Where(o => o.Status == request.Status.Value);

        if (request.Type.HasValue)
            query = query.Where(o => o.Type == request.Type.Value);

        if (!string.IsNullOrEmpty(request.SearchTerm))
        {
            var term = request.SearchTerm.Trim();
            query = query.Where(o => o.OrderNumber.Contains(term) || 
                                     o.LocalId!.Contains(term) ||
                                     o.Lines.Any(l => l.ItemBarcode == term || l.Item.ItemCode == term));
        }

        var list = request.DisableLimit
            ? await query.OrderByDescending(o => o.OrderDate).ToListAsync(cancellationToken)
            : await query.OrderByDescending(o => o.OrderDate).Take(100).ToListAsync(cancellationToken);
        return list.Select(PosOrderMapper.MapToDto).ToList();
    }
}

// ========================================================
// 4. استعلام جلب ملخص الوردية والتقرير المالي (Z-Report)
// ========================================================
public class GetSessionSummaryQuery : IRequest<PosSessionSummaryDto>
{
    public int SessionId { get; set; }
}

public class GetSessionSummaryQueryHandler : IRequestHandler<GetSessionSummaryQuery, PosSessionSummaryDto>
{
    private readonly IERPDbContext _context;
    public GetSessionSummaryQueryHandler(IERPDbContext context) => _context = context;

    public async Task<PosSessionSummaryDto> Handle(GetSessionSummaryQuery request, CancellationToken cancellationToken)
    {
        var session = await _context.PosSessions
            .Include(s => s.PosConfig)
            .Include(s => s.OpenedByUser)
            .Include(s => s.ClosedByUser)
            .Include(s => s.Orders).ThenInclude(o => o.Payments).ThenInclude(p => p.PaymentMethod)
            .Include(s => s.CashMovements)
            .FirstOrDefaultAsync(s => s.Id == request.SessionId, cancellationToken)
            ?? throw new Exception("الوردية غير موجودة.");

        var orders = session.Orders.Where(o => o.Status == PosOrderStatus.Completed).ToList();
        var sales = orders.Where(o => o.Type == PosOrderType.Sale || o.Type == PosOrderType.CreditSale).ToList();
        var refunds = orders.Where(o => o.Type == PosOrderType.Refund).ToList();

        // 1. جلب جميع مدفوعات هذه الوردية من قاعدة البيانات
        var allPayments = await _context.PosPayments
            .Include(p => p.PaymentMethod)
            .Where(p => p.SessionId == session.Id)
            .ToListAsync(cancellationToken);

        // 2. مبيعات كاش وكارت وآجل
        var cashSales = allPayments
            .Where(p => p.Type == PosPaymentType.Payment && p.PaymentMethod.Type == PaymentMethodType.Cash)
            .Sum(p => p.Amount);

        var cardSales = allPayments
            .Where(p => p.Type == PosPaymentType.Payment && p.PaymentMethod.Type == PaymentMethodType.BankCard)
            .Sum(p => p.Amount);

        var creditSales = sales.Where(o => o.Type == PosOrderType.CreditSale).Sum(o => o.RemainingAmount);

        // 3. مرتجعات إجمالية ونقدية
        var totalRefundsAmount = refunds.Sum(o => o.TotalAmount);
        var cashRefunds = allPayments
            .Where(p => p.Type == PosPaymentType.Refund && p.PaymentMethod.Type == PaymentMethodType.Cash)
            .Sum(p => p.Amount);

        // 4. حركات الخزينة
        var cashIn = session.CashMovements.Where(m => m.Type == PosCashMovementType.CashIn).Sum(m => m.Amount);
        var cashOut = session.CashMovements.Where(m => m.Type == PosCashMovementType.CashOut || m.Type == PosCashMovementType.PettyCash).Sum(m => m.Amount);
        var cashDrop = session.CashMovements.Where(m => m.Type == PosCashMovementType.CashDrop).Sum(m => m.Amount);

        // 5. تحصيلات الديون
        var debtCollections = allPayments
            .Where(p => p.Type == PosPaymentType.DebtCollection)
            .Sum(p => p.Amount);

        var cashDebtCollections = allPayments
            .Where(p => p.Type == PosPaymentType.DebtCollection && p.PaymentMethod.Type == PaymentMethodType.Cash)
            .Sum(p => p.Amount);

        // 6. حساب الدفترية المتوقعة (الرصيد الدفتري المتوقع في الخزينة)
        var expectedBalance = session.OpeningBalance + cashSales - cashRefunds + cashDebtCollections + cashIn - cashOut - cashDrop;

        // 7. تفصيل وسائل الدفع (مقبوضات - مرتجعات)
        var breakdown = allPayments
            .GroupBy(p => new { p.PaymentMethod.NameAr, p.PaymentMethod.Code })
            .Select(g => new PaymentMethodSummaryDto
            {
                PaymentMethodName = g.Key.NameAr,
                PaymentMethodCode = g.Key.Code,
                TotalAmount = g.Sum(p => p.Type == PosPaymentType.Refund ? -p.Amount : p.Amount),
                TransactionCount = g.Count()
            })
            .ToList();

        return new PosSessionSummaryDto
        {
            SessionId = session.Id,
            SessionNumber = session.SessionNumber,
            PosConfigName = session.PosConfig.NameAr,
            OpenedByUserName = session.OpenedByUser?.FullNameAr ?? session.OpenedByUser?.Username ?? string.Empty,
            ClosedByUserName = session.ClosedByUser?.FullNameAr ?? session.ClosedByUser?.Username,
            OpenedAt = session.OpenedAt,
            ClosedAt = session.ClosedAt,
            OpeningBalance = session.OpeningBalance,
            ClosingBalance = session.ClosingBalance,
            ExpectedBalance = expectedBalance,
            Difference = session.Difference ?? (session.ClosingBalance.HasValue ? session.ClosingBalance.Value - expectedBalance : 0m),
            DifferenceNotes = session.DifferenceNotes,
            TotalOrdersCount = session.Orders.Count,
            TotalSalesAmount = sales.Sum(o => o.TotalAmount),
            CashSalesAmount = cashSales,
            CardSalesAmount = cardSales,
            CreditSalesAmount = creditSales,
            TotalRefundsCount = refunds.Count,
            TotalRefundsAmount = totalRefundsAmount,
            CashRefundsAmount = cashRefunds,
            TotalCashInAmount = cashIn,
            TotalCashOutAmount = cashOut,
            TotalCashDropAmount = cashDrop,
            TotalDebtCollectionAmount = debtCollections,
            PaymentMethodsBreakdown = breakdown
        };
    }
}

// ========================================================
// 5. استعلام جلب كتالوج المنتجات لنقطة البيع (Pos Catalog)
// ========================================================
public class GetPosProductsQuery : IRequest<List<PosProductDto>>
{
    public int PosConfigId { get; set; }
    public int? WarehouseId { get; set; }
}

public class GetPosProductsQueryHandler : IRequestHandler<GetPosProductsQuery, List<PosProductDto>>
{
    private readonly IERPDbContext _context;
    public GetPosProductsQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<PosProductDto>> Handle(GetPosProductsQuery request, CancellationToken cancellationToken)
    {
        var config = await _context.PosConfigs
            .AsNoTracking()
            .Include(c => c.Warehouses)
            .FirstOrDefaultAsync(c => c.Id == request.PosConfigId, cancellationToken)
            ?? throw new Exception("إعدادات نقطة البيع غير موجودة.");

        var warehouseId = config.DefaultWarehouseId;
        if (request.WarehouseId.HasValue && request.WarehouseId.Value > 0 && config.AllowMultipleWarehouses)
        {
            if (config.Warehouses.Any(w => w.WarehouseId == request.WarehouseId.Value))
                warehouseId = request.WarehouseId.Value;
        }

        // جلب جميع الأصناف النشطة مع الوحدات والباركودات الإضافية
        var items = await _context.Items
            .AsNoTracking()
            .Include(i => i.PrimaryUOM)
            .Include(i => i.SecondaryUOM)
            .Include(i => i.Category)
            .Include(i => i.Barcodes)
            .Where(i => i.IsActive)
            .ToListAsync(cancellationToken);

        // جلب أرصدة المستودع المختار لنقطة البيع
        var balances = await _context.ItemWarehouseBalances
            .AsNoTracking()
            .Where(b => b.WarehouseId == warehouseId)
            .ToListAsync(cancellationToken);

        // جلب قوائم الأسعار لتقييم السعر ديناميكياً مع المكونات وتفاصيل الأصناف المكونة لها
        var priceLists = await _context.PriceLists.AsNoTracking().ToListAsync(cancellationToken);
        var priceListItems = await _context.PriceListItems
            .AsNoTracking()
            .Include(pi => pi.Components)
                .ThenInclude(c => c.ComponentItem)
            .ToListAsync(cancellationToken);

        var activePriceList = priceLists.FirstOrDefault(pl => pl.Id == config.DefaultPriceListId);

        var list = new List<PosProductDto>();
        foreach (var item in items)
        {
            var activePriceListItem = priceListItems
                .FirstOrDefault(pi => pi.PriceListId == config.DefaultPriceListId && pi.ItemId == item.Id);

            decimal availableQty = 0m;
            decimal unitCost = 0m;
            var hasComponents = activePriceListItem != null && activePriceListItem.Components.Any();

            if (hasComponents)
            {
                // صنف مجمع (Combo) - حساب الرصيد وتكلفة الوحدة بناءً على مكوناته
                var compQtyLimits = new List<decimal>();
                foreach (var comp in activePriceListItem!.Components)
                {
                    var compBal = balances.FirstOrDefault(b => b.ItemId == comp.ComponentItemId);
                    var compAvail = compBal != null ? (compBal.Quantity - compBal.ReservedQuantity) : 0m;
                    var limit = comp.Quantity > 0 ? (compAvail / comp.Quantity) : 0m;
                    compQtyLimits.Add(limit);

                    var compCost = compBal != null && compBal.AverageCost > 0 
                        ? compBal.AverageCost 
                        : comp.ComponentItem.CurrentCost;
                    unitCost += compCost * comp.Quantity;
                }
                availableQty = compQtyLimits.Any() ? compQtyLimits.Min() : 0m;
            }
            else
            {
                // صنف عادي
                var bal = balances.FirstOrDefault(b => b.ItemId == item.Id);
                availableQty = bal != null ? (bal.Quantity - bal.ReservedQuantity) : 0m;
                unitCost = bal != null ? bal.AverageCost : (item.CurrentCost > 0 ? item.CurrentCost : item.LastPurchaseCost);
            }

            var trackInventory = item.TrackInventory || hasComponents;

            if (trackInventory && availableQty <= 0 && !config.AllowNegativeInventory)
            {
                continue;
            }

            var price = activePriceList != null 
                ? PosOrderQueriesHelper.CalculatePrice(item, activePriceList, priceListItems, priceLists)
                : item.LastPurchaseCost;

            list.Add(new PosProductDto
            {
                Id = item.Id,
                ItemCode = item.ItemCode,
                NameAr = item.NameAr,
                NameEn = item.NameEn,
                Description = item.Description,
                Barcode = item.Barcode,
                AdditionalBarcodes = item.Barcodes.Select(b => b.Barcode).Where(b => !string.IsNullOrWhiteSpace(b)).ToList(),
                CategoryId = item.CategoryId,
                CategoryName = item.Category?.NameAr ?? string.Empty,
                PrimaryUOMId = item.PrimaryUOMId,
                PrimaryUOMCode = item.PrimaryUOM.Code,
                PrimaryUOMName = item.PrimaryUOM.NameAr,
                SecondaryUOMId = item.SecondaryUOMId,
                SecondaryUOMCode = item.SecondaryUOM?.Code,
                SecondaryUOMName = item.SecondaryUOM?.NameAr,
                ConversionFactor = item.ConversionFactor > 0 ? item.ConversionFactor : 1m,
                UnitPrice = price,
                UnitCost = unitCost,
                TrackInventory = trackInventory,
                IsBatchTracked = item.IsBatchTracked,
                IsSerialTracked = item.IsSerialTracked,
                AvailableQuantity = availableQty
            });
        }

        return list;
    }
}

// ========================================================
// 6. استعلام جلب الحركات النقدية للوردية
// ========================================================
public class GetSessionCashMovementsQuery : IRequest<List<PosCashMovementDto>>
{
    public int SessionId { get; set; }
}

public class GetSessionCashMovementsQueryHandler : IRequestHandler<GetSessionCashMovementsQuery, List<PosCashMovementDto>>
{
    private readonly IERPDbContext _context;
    public GetSessionCashMovementsQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<PosCashMovementDto>> Handle(GetSessionCashMovementsQuery request, CancellationToken cancellationToken)
    {
        return await _context.PosCashMovements
            .AsNoTracking()
            .Include(m => m.Session)
            .Include(m => m.PerformedByUser)
            .Where(m => m.SessionId == request.SessionId)
            .OrderByDescending(m => m.MovementDate)
            .Select(m => new PosCashMovementDto
            {
                Id = m.Id,
                SessionId = m.SessionId,
                SessionNumber = m.Session.SessionNumber,
                Type = m.Type,
                Amount = m.Amount,
                Reason = m.Reason,
                Reference = m.Reference,
                Notes = m.Notes,
                MovementDate = m.MovementDate,
                PerformedByUserId = m.PerformedByUserId,
                PerformedByUserName = m.PerformedByUser.FullNameAr ?? m.PerformedByUser.Username
            })
            .ToListAsync(cancellationToken);
    }
}

// ========================================================
// المساعد
// ========================================================
public static class PosOrderQueriesHelper
{

    public static decimal CalculatePrice(Item item, PriceList priceList, List<PriceListItem> allPriceListItems, List<PriceList> allPriceLists, HashSet<int>? visitedIds = null)
    {
        visitedIds ??= new HashSet<int>();
        if (!visitedIds.Add(priceList.Id))
        {
            return 0m;
        }

        var now = DateTime.Today;
        if ((priceList.ValidFrom.HasValue && now < priceList.ValidFrom.Value.Date) ||
            (priceList.ValidTo.HasValue && now > priceList.ValidTo.Value.Date))
        {
            if (priceList.BasePriceListId.HasValue)
            {
                var fallbackBase = allPriceLists.FirstOrDefault(pl => pl.Id == priceList.BasePriceListId.Value);
                if (fallbackBase != null)
                {
                    return CalculatePrice(item, fallbackBase, allPriceListItems, allPriceLists, visitedIds);
                }
            }
            return 0m;
        }

        if (priceList.Type == PriceListType.Fixed)
        {
            var itemPrice = allPriceListItems.FirstOrDefault(pi => pi.PriceListId == priceList.Id && pi.ItemId == item.Id);
            if (itemPrice != null)
            {
                return itemPrice.UnitPrice;
            }

            if (priceList.BasePriceListId.HasValue)
            {
                var baseList = allPriceLists.FirstOrDefault(pl => pl.Id == priceList.BasePriceListId.Value);
                if (baseList != null)
                {
                    return CalculatePrice(item, baseList, allPriceListItems, allPriceLists, visitedIds);
                }
            }

            return 0m;
        }
        else // Dynamic (MarkupPercentage & DiscountPercentage are stored as decimal ratios, e.g., 0.15 for 15%)
        {
            decimal basePrice = 0m;
            if (priceList.BasePriceListId.HasValue)
            {
                var baseList = allPriceLists.FirstOrDefault(pl => pl.Id == priceList.BasePriceListId.Value);
                if (baseList != null)
                {
                    basePrice = CalculatePrice(item, baseList, allPriceListItems, allPriceLists, visitedIds);
                }
            }
            else
            {
                basePrice = item.CurrentCost;
            }

            var price = basePrice;
            if (priceList.MarkupPercentage.HasValue)
            {
                price *= (1 + priceList.MarkupPercentage.Value);
            }
            if (priceList.DiscountPercentage.HasValue)
            {
                price *= (1 - priceList.DiscountPercentage.Value);
            }
            return Math.Max(0m, price);
        }
    }
}
