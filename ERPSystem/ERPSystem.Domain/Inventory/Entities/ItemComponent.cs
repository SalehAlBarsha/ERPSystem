using ERPSystem.Domain.Common;

namespace ERPSystem.Domain.Inventory.Entities;

public class ItemComponent : AuditableEntity
{
    public int ParentItemId { get; set; }
    public Item ParentItem { get; set; } = null!;

    public int ComponentItemId { get; set; }
    public Item ComponentItem { get; set; } = null!;

    public decimal Quantity { get; set; } // الكمية المطلوبة من المكون لكل وحدة من الصنف الأب
}
