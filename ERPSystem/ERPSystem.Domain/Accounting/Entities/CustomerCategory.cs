using ERPSystem.Domain.Common;

namespace ERPSystem.Domain.Accounting.Entities;

public class CustomerCategory : AuditableEntity
{
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    
    public ICollection<Customer> Customers { get; set; } = new List<Customer>();
}
