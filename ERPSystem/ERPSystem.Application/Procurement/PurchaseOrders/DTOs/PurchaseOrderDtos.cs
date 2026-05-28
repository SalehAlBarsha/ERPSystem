using ERPSystem.Domain.Procurement.Enums;

namespace ERPSystem.Application.Procurement.PurchaseOrders.DTOs;

public class PurchaseOrderDto
{
    public int Id { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public DateTime OrderDate { get; set; }
    public DateTime ExpectedDeliveryDate { get; set; }
    public int VendorId { get; set; }
    public string VendorName { get; set; } = string.Empty;
    public int? PurchaseRequestId { get; set; }
    public int? SupplierQuotationId { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal NetAmount => TotalAmount + TaxAmount;
    public PurchaseOrderStatus Status { get; set; }
    public string? PaymentTerms { get; set; }
    public string? Notes { get; set; }
    public string? CreatedBy { get; set; }

    public List<PurchaseOrderLineDto> Lines { get; set; } = new();
}

public class PurchaseOrderLineDto
{
    public int Id { get; set; }
    public int ItemId { get; set; }
    public string ItemCode { get; set; } = string.Empty;
    public string ItemName { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    public decimal ReceivedQuantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal TotalPrice => Quantity * UnitPrice;
}
