using ERPSystem.Domain.Common;
using ERPSystem.Domain.Inventory.Entities;

namespace ERPSystem.Domain.Procurement.Entities;

public class ReceiptInspectionLine : BaseEntity
{
    public int ReceiptInspectionId { get; set; }
    public ReceiptInspection ReceiptInspection { get; set; } = null!;

    public int ItemId { get; set; }
    public Item Item { get; set; } = null!;

    public decimal InspectedQuantity { get; set; }
    public decimal AcceptedQuantity { get; set; }
    public decimal RejectedQuantity => InspectedQuantity - AcceptedQuantity;
    
    public string? RejectionReason { get; set; }
}
