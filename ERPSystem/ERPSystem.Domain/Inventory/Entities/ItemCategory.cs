using ERPSystem.Domain.Common;

namespace ERPSystem.Domain.Inventory.Entities;

public class ItemCategory : AuditableEntity
{
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public int? ParentCategoryId { get; set; }
    public ItemCategory? ParentCategory { get; set; }
    public ICollection<ItemCategory> SubCategories { get; set; } = new List<ItemCategory>();
    public bool IsActive { get; set; } = true;
}
