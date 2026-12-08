using ERPSystem.Domain.Procurement.Enums;

namespace ERPSystem.Application.Procurement.PurchaseInvoices;

public class PurchaseInvoiceLineDto
{
    public int Id { get; set; }
    public int? ItemId { get; set; }
    public string? ItemCode { get; set; }
    public string? ItemNameAr { get; set; }
    public string? Description { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TaxPercentage { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal LineTotal { get; set; }
    public int LineOrder { get; set; }
}

public class PurchaseInvoiceDto
{
    public int Id { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
    public string? VendorInvoiceNumber { get; set; }
    public PurchaseInvoiceType InvoiceType { get; set; }
    public PurchaseInvoiceStatus Status { get; set; }
    public DateTime InvoiceDate { get; set; }
    public DateTime? DueDate { get; set; }

    public int VendorId { get; set; }
    public string VendorCode { get; set; } = string.Empty;
    public string VendorName { get; set; } = string.Empty;

    public int BranchId { get; set; }
    public string BranchName { get; set; } = string.Empty;

    public int WarehouseId { get; set; }
    public string WarehouseName { get; set; } = string.Empty;

    public int? PurchaseOrderId { get; set; }
    public int? GoodsReceiptId { get; set; }
    public int? CostCenterId { get; set; }
    public string? CostCenterName { get; set; }

    public int? CurrencyId { get; set; }
    public string CurrencyCode { get; set; } = string.Empty;
    public decimal ExchangeRate { get; set; } = 1m;

    public decimal SubTotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal RemainingAmount { get; set; }

    public int? JournalEntryId { get; set; }
    public string? JournalEntryNumber { get; set; }
    public int? InventoryMovementId { get; set; }
    public int? OriginalInvoiceId { get; set; }
    public string? Notes { get; set; }

    public List<PurchaseInvoiceLineDto> Lines { get; set; } = new();
}
