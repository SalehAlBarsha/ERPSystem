namespace ERPSystem.Application.Procurement.FollowUps.DTOs;

public class SupplierFollowUpDto
{
    public int Id { get; set; }
    public int VendorId { get; set; }
    public string VendorName { get; set; } = string.Empty;
    public int? PurchaseOrderId { get; set; }
    public string PurchaseOrderNumber { get; set; } = string.Empty;
    public DateTime FollowUpDate { get; set; }
    public string? Notes { get; set; }
    public string? CreatedBy { get; set; }
}
