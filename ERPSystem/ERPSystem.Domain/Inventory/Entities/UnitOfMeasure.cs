using ERPSystem.Domain.Common;

namespace ERPSystem.Domain.Inventory.Entities;

public class UnitOfMeasure : AuditableEntity
{
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
}
