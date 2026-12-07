using ERPSystem.Domain.POS.Enums;
using System;
using System.Collections.Generic;

namespace ERPSystem.Application.POS.DTOs;

public class PosOrderDto
{
    public int Id { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public int SessionId { get; set; }
    public string SessionNumber { get; set; } = string.Empty;
    public string CashierName { get; set; } = string.Empty;
    public string BranchName { get; set; } = string.Empty;
    public int? WarehouseId { get; set; }
    public string? WarehouseName { get; set; }

    public int? CustomerId { get; set; }
    public string? CustomerName { get; set; }
    public string? CustomerPhone { get; set; }

    public DateTime OrderDate { get; set; }

    public decimal SubTotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal DiscountPercentage { get; set; }
    public decimal TaxableAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal ChangeAmount { get; set; }
    public decimal RemainingAmount { get; set; }

    public PosOrderStatus Status { get; set; }
    public string StatusName => Status switch
    {
        PosOrderStatus.Draft => "مسودة",
        PosOrderStatus.Completed => "مكتملة",
        PosOrderStatus.Refunded => "مرتجعة بالكامل",
        PosOrderStatus.PartiallyRefunded => "مرتجعة جزئياً",
        PosOrderStatus.Cancelled => "ملغية",
        _ => ""
    };

    public PosOrderType Type { get; set; }
    public string TypeName => Type switch
    {
        PosOrderType.Sale => "بيع",
        PosOrderType.Refund => "مرتجع",
        PosOrderType.CreditSale => "بيع آجل",
        _ => ""
    };

    public int? OriginalOrderId { get; set; }
    public string? OriginalOrderNumber { get; set; }

    public string? LocalId { get; set; }
    public bool IsSynced { get; set; }
    public DateTime? SyncedAt { get; set; }
    public string? Notes { get; set; }

    public List<PosOrderLineDto> Lines { get; set; } = new();
    public List<PosPaymentDto> Payments { get; set; } = new();
}

public class PosOrderLineDto
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public int ItemId { get; set; }
    public string ItemCode { get; set; } = string.Empty;
    public string ItemNameAr { get; set; } = string.Empty;
    public string? ItemBarcode { get; set; }

    public decimal Quantity { get; set; }
    public int UnitOfMeasureId { get; set; }
    public string UnitOfMeasureName { get; set; } = string.Empty;
    public decimal UnitPrice { get; set; }
    public decimal UnitCost { get; set; }

    public decimal DiscountPercentage { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal LineTotal { get; set; }

    public int LineOrder { get; set; }
    public string? Notes { get; set; }

    public int? OriginalLineId { get; set; }
    public decimal? ReturnedQuantity { get; set; }
}
