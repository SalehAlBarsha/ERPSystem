using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.POS.DTOs;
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
            .Include(o => o.Session).ThenInclude(s => s.OpenedByUser)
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

        return PosOrderQueriesHelper.MapToDto(order);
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
            .Include(o => o.Session).ThenInclude(s => s.OpenedByUser)
            .Include(o => o.Customer)
            .Include(o => o.OriginalOrder)
            .Include(o => o.Lines).ThenInclude(l => l.Item)
            .Include(o => o.Lines).ThenInclude(l => l.UnitOfMeasure)
            .Include(o => o.Payments).ThenInclude(p => p.PaymentMethod)
            .Where(o => o.SessionId == request.SessionId)
            .OrderByDescending(o => o.OrderDate)
            .ToListAsync(cancellationToken);

        return orders.Select(PosOrderQueriesHelper.MapToDto).ToList();
    }
}

// ========================================================
// 3. استعلام البحث المتقدم عن الفواتير
// ========================================================
public class SearchOrdersQuery : IRequest<List<PosOrderDto>>
{
    public int? PosConfigId { get; set; }
    public int? SessionId { get; set; }
    public int? CustomerId { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public PosOrderStatus? Status { get; set; }
    public PosOrderType? Type { get; set; }
    public string? SearchTerm { get; set; } // رقم الفاتورة أو الباركود
}

public class SearchOrdersQueryHandler : IRequestHandler<SearchOrdersQuery, List<PosOrderDto>>
{
    private readonly IERPDbContext _context;
    public SearchOrdersQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<PosOrderDto>> Handle(SearchOrdersQuery request, CancellationToken cancellationToken)
    {
        var query = _context.PosOrders
            .Include(o => o.Session).ThenInclude(s => s.OpenedByUser)
            .Include(o => o.Customer)
            .Include(o => o.OriginalOrder)
            .Include(o => o.Lines).ThenInclude(l => l.Item)
            .Include(o => o.Lines).ThenInclude(l => l.UnitOfMeasure)
            .Include(o => o.Payments).ThenInclude(p => p.PaymentMethod)
            .AsQueryable();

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

        var list = await query.OrderByDescending(o => o.OrderDate).Take(100).ToListAsync(cancellationToken);
        return list.Select(PosOrderQueriesHelper.MapToDto).ToList();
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

        // 1. مبيعات كاش وكارت وآجل
        var cashSales = sales.SelectMany(o => o.Payments)
            .Where(p => p.PaymentMethod.Type == PaymentMethodType.Cash)
            .Sum(p => p.Amount);

        var cardSales = sales.SelectMany(o => o.Payments)
            .Where(p => p.PaymentMethod.Type == PaymentMethodType.BankCard)
            .Sum(p => p.Amount);

        var creditSales = sales.Where(o => o.Type == PosOrderType.CreditSale).Sum(o => o.RemainingAmount);

        // 2. مرتجعات
        var totalRefundsAmount = refunds.Sum(o => o.TotalAmount);

        // 3. حركات الخزينة
        var cashIn = session.CashMovements.Where(m => m.Type == PosCashMovementType.CashIn).Sum(m => m.Amount);
        var cashOut = session.CashMovements.Where(m => m.Type == PosCashMovementType.CashOut || m.Type == PosCashMovementType.PettyCash).Sum(m => m.Amount);
        var cashDrop = session.CashMovements.Where(m => m.Type == PosCashMovementType.CashDrop).Sum(m => m.Amount);

        // 4. تحصيلات الديون في الوردية (المرتبطة بتواريخ الوردية)
        var sessionClosedAt = session.ClosedAt ?? DateTime.UtcNow;
        var debtCollections = await _context.PosPayments
            .Where(p => p.Type == PosPaymentType.DebtCollection && 
                        p.PaymentDate >= session.OpenedAt && 
                        p.PaymentDate <= sessionClosedAt)
            .SumAsync(p => p.Amount, cancellationToken);

        // 5. حساب الدفترية المتوقعة
        var expectedBalance = session.OpeningBalance + cashSales - totalRefundsAmount + cashIn - cashOut - cashDrop + debtCollections;

        // 6. تفصيل وسائل الدفع (مقبوضات - مرتجعات)
        var allPayments = await _context.PosPayments
            .Include(p => p.PaymentMethod)
            .Where(p => p.Order.SessionId == session.Id || 
                        (p.Type == PosPaymentType.DebtCollection && p.PaymentDate >= session.OpenedAt && p.PaymentDate <= sessionClosedAt))
            .ToListAsync(cancellationToken);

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
}

public class GetPosProductsQueryHandler : IRequestHandler<GetPosProductsQuery, List<PosProductDto>>
{
    private readonly IERPDbContext _context;
    public GetPosProductsQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<PosProductDto>> Handle(GetPosProductsQuery request, CancellationToken cancellationToken)
    {
        var config = await _context.PosConfigs
            .FirstOrDefaultAsync(c => c.Id == request.PosConfigId, cancellationToken)
            ?? throw new Exception("إعدادات نقطة البيع غير موجودة.");

        // جلب جميع الأصناف النشطة
        var items = await _context.Items
            .Include(i => i.PrimaryUOM)
            .Include(i => i.Category)
            .Where(i => i.IsActive)
            .ToListAsync(cancellationToken);

        // جلب أرصدة المستودع الافتراضي لنقطة البيع
        var balances = await _context.ItemWarehouseBalances
            .Where(b => b.WarehouseId == config.DefaultWarehouseId)
            .ToListAsync(cancellationToken);

        // جلب قوائم الأسعار لتقييم السعر ديناميكياً
        var priceLists = await _context.PriceLists.ToListAsync(cancellationToken);
        var priceListItems = await _context.PriceListItems.ToListAsync(cancellationToken);

        var activePriceList = priceLists.FirstOrDefault(pl => pl.Id == config.DefaultPriceListId);

        var list = new List<PosProductDto>();
        foreach (var item in items)
        {
            var bal = balances.FirstOrDefault(b => b.ItemId == item.Id);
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
                CategoryId = item.CategoryId,
                CategoryName = item.Category?.NameAr ?? string.Empty,
                PrimaryUOMId = item.PrimaryUOMId,
                PrimaryUOMCode = item.PrimaryUOM.Code,
                PrimaryUOMName = item.PrimaryUOM.NameAr,
                UnitPrice = price,
                TrackInventory = item.TrackInventory,
                IsBatchTracked = item.IsBatchTracked,
                IsSerialTracked = item.IsSerialTracked,
                AvailableQuantity = bal != null ? (bal.Quantity - bal.ReservedQuantity) : 0m
            });
        }

        return list;
    }
}

// ========================================================
// المساعد
// ========================================================
internal static class PosOrderQueriesHelper
{
    public static PosOrderDto MapToDto(PosOrder order)
    {
        return new PosOrderDto
        {
            Id = order.Id,
            OrderNumber = order.OrderNumber,
            SessionId = order.SessionId,
            SessionNumber = order.Session?.SessionNumber ?? string.Empty,
            CashierName = order.Session?.OpenedByUser?.FullNameAr ?? order.Session?.OpenedByUser?.Username ?? string.Empty,
            CustomerId = order.CustomerId,
            CustomerName = order.Customer?.NameAr ?? order.Customer?.NameEn,
            CustomerPhone = order.Customer?.Phone,
            OrderDate = order.OrderDate,
            SubTotal = order.SubTotal,
            DiscountAmount = order.DiscountAmount,
            DiscountPercentage = order.DiscountPercentage,
            TaxableAmount = order.TaxableAmount,
            TaxAmount = order.TaxAmount,
            TotalAmount = order.TotalAmount,
            PaidAmount = order.PaidAmount,
            ChangeAmount = order.ChangeAmount,
            RemainingAmount = order.RemainingAmount,
            Status = order.Status,
            Type = order.Type,
            OriginalOrderId = order.OriginalOrderId,
            OriginalOrderNumber = order.OriginalOrder?.OrderNumber,
            LocalId = order.LocalId,
            IsSynced = order.IsSynced,
            SyncedAt = order.SyncedAt,
            Notes = order.Notes,
            Lines = order.Lines.Select(l => new PosOrderLineDto
            {
                Id = l.Id,
                OrderId = l.OrderId,
                ItemId = l.ItemId,
                ItemCode = l.Item?.ItemCode ?? string.Empty,
                ItemNameAr = l.ItemNameAr,
                ItemBarcode = l.ItemBarcode,
                Quantity = l.Quantity,
                UnitOfMeasureId = l.UnitOfMeasureId,
                UnitOfMeasureName = l.UnitOfMeasure?.NameAr ?? string.Empty,
                UnitPrice = l.UnitPrice,
                UnitCost = l.UnitCost,
                DiscountPercentage = l.DiscountPercentage,
                DiscountAmount = l.DiscountAmount,
                TaxAmount = l.TaxAmount,
                LineTotal = l.LineTotal,
                LineOrder = l.LineOrder,
                Notes = l.Notes,
                OriginalLineId = l.OriginalLineId,
                ReturnedQuantity = l.ReturnedQuantity
            }).ToList(),
            Payments = order.Payments.Select(p => new PosPaymentDto
            {
                Id = p.Id,
                OrderId = p.OrderId,
                OrderNumber = order.OrderNumber,
                PaymentMethodId = p.PaymentMethodId,
                PaymentMethodName = p.PaymentMethod?.NameAr ?? string.Empty,
                PaymentMethodCode = p.PaymentMethod?.Code ?? string.Empty,
                Amount = p.Amount,
                PaymentDate = p.PaymentDate,
                Reference = p.Reference,
                Type = p.Type,
                Notes = p.Notes,
                IsUnallocated = p.IsUnallocated,
                IsAllocated = p.IsAllocated
            }).ToList()
        };
    }

    public static decimal CalculatePrice(Item item, PriceList priceList, List<PriceListItem> allPriceListItems, List<PriceList> allPriceLists)
    {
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
                    return CalculatePrice(item, baseList, allPriceListItems, allPriceLists);
                }
            }

            return 0m;
        }
        else // Dynamic
        {
            decimal basePrice = 0m;
            if (priceList.BasePriceListId.HasValue)
            {
                var baseList = allPriceLists.FirstOrDefault(pl => pl.Id == priceList.BasePriceListId.Value);
                if (baseList != null)
                {
                    basePrice = CalculatePrice(item, baseList, allPriceListItems, allPriceLists);
                }
            }
            else
            {
                basePrice = item.CurrentCost;
            }

            var price = basePrice;
            if (priceList.MarkupPercentage.HasValue)
            {
                price = price * (1 + (priceList.MarkupPercentage.Value / 100m));
            }
            if (priceList.DiscountPercentage.HasValue)
            {
                price = price * (1 - (priceList.DiscountPercentage.Value / 100m));
            }
            return price;
        }
    }
}
