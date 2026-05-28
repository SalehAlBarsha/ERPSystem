using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Common;

namespace ERPSystem.Domain.Inventory.Entities;

public class Warehouse : AuditableEntity
{
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string? Address { get; set; }
    public bool IsActive { get; set; } = true;

    // Dynamic link to inventory account from chart of accounts
    // If null, the default account from system settings is used
    public int? InventoryAccountId { get; set; }
    public Account? InventoryAccount { get; set; }
}
