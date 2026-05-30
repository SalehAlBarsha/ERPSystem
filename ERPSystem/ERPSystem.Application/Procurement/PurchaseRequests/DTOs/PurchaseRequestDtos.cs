using ERPSystem.Domain.Procurement.Enums;

namespace ERPSystem.Application.Procurement.PurchaseRequests.DTOs;

public class PurchaseRequestDto
{
    public int Id { get; set; }
    public string RequestNumber { get; set; } = string.Empty;
    public DateTime RequestDate { get; set; }
    public string? Department { get; set; }
    public int? DepartmentId { get; set; }
    public DateTime ExpectedDate { get; set; }
    public PurchaseRequestStatus Status { get; set; }
    public string? Notes { get; set; }
    public string? CreatedBy { get; set; }
    
    public List<PurchaseRequestLineDto> Lines { get; set; } = new();
}

public class PurchaseRequestLineDto
{
    public int Id { get; set; }
    public int ItemId { get; set; }
    public string ItemCode { get; set; } = string.Empty;
    public string ItemName { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal Quantity { get; set; }
    public int UnitOfMeasureId { get; set; }
    public string UOMName { get; set; } = string.Empty;
}
