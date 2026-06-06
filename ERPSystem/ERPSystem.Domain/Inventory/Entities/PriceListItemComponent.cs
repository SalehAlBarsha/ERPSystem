using ERPSystem.Domain.Common;

namespace ERPSystem.Domain.Inventory.Entities;

public class PriceListItemComponent : AuditableEntity
{
    public int PriceListItemId { get; set; }
    public PriceListItem PriceListItem { get; set; } = null!;

    public int ComponentItemId { get; set; }
    public Item ComponentItem { get; set; } = null!;

    public decimal Quantity { get; set; } // الكمية المطلوبة من المكون لكل وحدة من الصنف الأب في قائمة الأسعار
}
