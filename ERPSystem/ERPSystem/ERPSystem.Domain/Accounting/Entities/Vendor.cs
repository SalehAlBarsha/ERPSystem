using ERPSystem.Domain.Common;

namespace ERPSystem.Domain.Accounting.Entities;

public class Vendor : AuditableEntity
{
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Address { get; set; }
    public string? TaxNumber { get; set; }
    public int? AccountId { get; set; } // Link to Chart of Accounts
    public Account? Account { get; set; }
    
    public int? CategoryId { get; set; }
    public VendorCategory? Category { get; set; }
    
    public Customer? LinkedCustomer { get; set; }
    public decimal Balance { get; set; }                  // الرصيد التراكمي للمورد (دائن)
    
    public bool IsActive { get; set; } = true;
    public byte[]? RowVersion { get; set; }
}
