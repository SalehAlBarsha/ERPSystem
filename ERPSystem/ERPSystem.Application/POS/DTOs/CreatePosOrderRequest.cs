using ERPSystem.Domain.POS.Enums;
using System;
using System.Collections.Generic;

namespace ERPSystem.Application.POS.DTOs;

public class CreatePosOrderRequest
{
    public string? LocalId { get; set; }
    public string? OrderNumber { get; set; }
    public int? WarehouseId { get; set; }
    public int? CustomerId { get; set; }
    public DateTime OrderDate { get; set; }

    public decimal SubTotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal DiscountPercentage { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal ChangeAmount { get; set; }
    public decimal RemainingAmount { get; set; }

    public PosOrderType Type { get; set; }
    public string? Notes { get; set; }

    public List<CreatePosOrderLineRequest> Lines { get; set; } = new();
    public List<CreatePosPaymentRequest> Payments { get; set; } = new();
}

public class CreatePosOrderLineRequest
{
    public int ItemId { get; set; }
    public string ItemNameAr { get; set; } = string.Empty;
    public string? ItemBarcode { get; set; }
    public decimal Quantity { get; set; }
    public int UnitOfMeasureId { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal UnitCost { get; set; }
    public decimal DiscountPercentage { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal LineTotal { get; set; }
    public int LineOrder { get; set; }
    public string? Notes { get; set; }
    public List<string>? SerialNumbers { get; set; }
    public int? ItemBatchId { get; set; }
}

public class CreatePosPaymentRequest
{
    public int PaymentMethodId { get; set; }
    public decimal Amount { get; set; }
    public string? Reference { get; set; }
    public PosPaymentType Type { get; set; }
    public string? Notes { get; set; }
}
