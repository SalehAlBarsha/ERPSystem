using ERPSystem.Domain.Common;

namespace ERPSystem.Domain.Inventory.Entities;

public class PriceListItem : AuditableEntity
{
    public int PriceListId { get; set; }
    public PriceList PriceList { get; set; } = null!;
    public int ItemId { get; set; }
    public Item Item { get; set; } = null!;
    public decimal UnitPrice { get; set; }
    public decimal? MinQuantity { get; set; }   // الكمية الدنيا للحصول على هذا السعر
    public decimal? MaxDiscount { get; set; }    // أقصى خصم مسموح به لهذا الصنف
    public ICollection<PriceListItemComponent> Components { get; set; } = new List<PriceListItemComponent>();
}
