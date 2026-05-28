using ERPSystem.Domain.Common;
using ERPSystem.Domain.Inventory.Entities;

namespace ERPSystem.Domain.Procurement.Entities;

public class GoodsReceiptLine : BaseEntity
{
    public int GoodsReceiptId { get; set; }
    public GoodsReceipt GoodsReceipt { get; set; } = null!;

    public int ItemId { get; set; }
    public Item Item { get; set; } = null!;

    public decimal ReceivedQuantity { get; set; }
    public string? Notes { get; set; }
}
