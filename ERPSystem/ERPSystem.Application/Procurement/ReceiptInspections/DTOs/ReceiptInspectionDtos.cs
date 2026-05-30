using ERPSystem.Domain.Procurement.Enums;

namespace ERPSystem.Application.Procurement.ReceiptInspections.DTOs;

public class ReceiptInspectionDto
{
    public int Id { get; set; }
    public string InspectionNumber { get; set; } = string.Empty;
    public DateTime InspectionDate { get; set; }
    public int GoodsReceiptId { get; set; }
    public string GoodsReceiptNumber { get; set; } = string.Empty;
    public int? InspectorEmployeeId { get; set; }
    public string? InspectorName { get; set; }
    public ReceiptInspectionStatus OverallResult { get; set; }
    public string? Notes { get; set; }

    public List<ReceiptInspectionLineDto> Lines { get; set; } = new();
}

public class ReceiptInspectionLineDto
{
    public int Id { get; set; }
    public int ItemId { get; set; }
    public string ItemCode { get; set; } = string.Empty;
    public string ItemName { get; set; } = string.Empty;
    public decimal InspectedQuantity { get; set; }
    public decimal AcceptedQuantity { get; set; }
    public decimal RejectedQuantity => InspectedQuantity - AcceptedQuantity;
    public string? RejectionReason { get; set; }
}
