using ERPSystem.Domain.Common;

namespace ERPSystem.Domain.Accounting.Entities;

public class Bank : AuditableEntity
{
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string AccountNumber { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;

    public int AccountId { get; set; }
    public Account Account { get; set; } = null!;
}
