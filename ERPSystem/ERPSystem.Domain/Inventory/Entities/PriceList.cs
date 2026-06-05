using ERPSystem.Domain.Common;
using ERPSystem.Domain.Inventory.Enums;

namespace ERPSystem.Domain.Inventory.Entities;

public class PriceList : AuditableEntity
{
    public string Code { get; set; } = string.Empty;           // "RETAIL", "WHOLESALE"
    public string NameAr { get; set; } = string.Empty;
    public string? NameEn { get; set; }
    public PriceListType Type { get; set; }    // Fixed, Dynamic
    public bool IsActive { get; set; } = true;
    public bool IsDefault { get; set; }

    // للقوائم الديناميكية
    public decimal? MarkupPercentage { get; set; }     // هامش الربح %
    public decimal? DiscountPercentage { get; set; }    // خصم %
    public int? BasePriceListId { get; set; }           // القائمة الأساسية
    public PriceList? BasePriceList { get; set; }

    public DateTime? ValidFrom { get; set; }
    public DateTime? ValidTo { get; set; }

    public ICollection<PriceListItem> Items { get; set; } = new List<PriceListItem>();
}
