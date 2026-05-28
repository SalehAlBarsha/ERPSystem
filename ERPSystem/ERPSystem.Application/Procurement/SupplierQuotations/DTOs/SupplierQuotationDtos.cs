using ERPSystem.Domain.Procurement.Enums;

namespace ERPSystem.Application.Procurement.SupplierQuotations.DTOs;

public class SupplierQuotationDto
{
    public int Id { get; set; }
    public string QuotationNumber { get; set; } = string.Empty;
    public DateTime QuotationDate { get; set; }
    public DateTime ValidUntil { get; set; }
    public int VendorId { get; set; }
    public string VendorName { get; set; } = string.Empty;
    public int? PurchaseRequestId { get; set; }
    public decimal TotalAmount { get; set; }
    public SupplierQuotationStatus Status { get; set; }
    public string? Notes { get; set; }
    public string? CreatedBy { get; set; }

    public List<SupplierQuotationLineDto> Lines { get; set; } = new();
}

public class SupplierQuotationLineDto
{
    public int Id { get; set; }
    public int ItemId { get; set; }
    public string ItemCode { get; set; } = string.Empty;
    public string ItemName { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal TotalPrice => Quantity * UnitPrice;
}
