using ERPSystem.Domain.Common;

namespace ERPSystem.Domain.Accounting.Entities;

public class CostCenter : AuditableEntity
{
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public int? ParentId { get; set; }
    public CostCenter? Parent { get; set; }
    public bool IsActive { get; set; } = true;
}
