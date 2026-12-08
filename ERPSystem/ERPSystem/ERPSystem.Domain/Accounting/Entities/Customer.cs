using ERPSystem.Domain.Common;

namespace ERPSystem.Domain.Accounting.Entities;

public class Customer : AuditableEntity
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
    public CustomerCategory? Category { get; set; }
    
    public decimal CreditLimit { get; set; }              // الحد الائتماني للآجل والتقسيط
    public decimal Balance { get; set; }                  // الرصيد المالي التراكمي
    public int? LinkedVendorId { get; set; }              // المورد المرتبط للمقاصة
    public Vendor? LinkedVendor { get; set; }
    
    public string? SecondaryPhone { get; set; }           // رقم بديل
    public string? IdNumber { get; set; }                 // رقم الهوية (للتقسيط والضامن)
    public int Points { get; set; }                      // نقاط الولاء للعميل
    
    public bool IsActive { get; set; } = true;
    public byte[]? RowVersion { get; set; }
}
