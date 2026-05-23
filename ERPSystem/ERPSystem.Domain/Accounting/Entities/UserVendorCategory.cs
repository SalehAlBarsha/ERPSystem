using ERPSystem.Domain.Identity.Entities;

namespace ERPSystem.Domain.Accounting.Entities;

public class UserVendorCategory
{
    public int Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public AppUser? User { get; set; }

    public int VendorCategoryId { get; set; }
    public VendorCategory? VendorCategory { get; set; }
}
