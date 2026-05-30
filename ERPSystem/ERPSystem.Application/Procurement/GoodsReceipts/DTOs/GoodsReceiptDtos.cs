using ERPSystem.Domain.Procurement.Enums;

namespace ERPSystem.Application.Procurement.GoodsReceipts.DTOs;

public class GoodsReceiptDto
{
    public int Id { get; set; }
    public string ReceiptNumber { get; set; } = string.Empty;
    public DateTime ReceiptDate { get; set; }
    public int VendorId { get; set; }
    public string VendorName { get; set; } = string.Empty;
    public int WarehouseId { get; set; }
    public string WarehouseName { get; set; } = string.Empty;
    public int? PurchaseOrderId { get; set; }
    public int? ReceivedByEmployeeId { get; set; }
    public string? ReceivedBy { get; set; }
    public GoodsReceiptStatus Status { get; set; }
    public string? Notes { get; set; }
    
    public List<GoodsReceiptLineDto> Lines { get; set; } = new();
}

public class GoodsReceiptLineDto
{
    public int Id { get; set; }
    public int ItemId { get; set; }
    public string ItemCode { get; set; } = string.Empty;
    public string ItemName { get; set; } = string.Empty;
    public decimal ReceivedQuantity { get; set; }
    public string? Notes { get; set; }
}
