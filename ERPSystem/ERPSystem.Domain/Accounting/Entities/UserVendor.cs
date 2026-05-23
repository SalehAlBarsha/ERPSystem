namespace ERPSystem.Domain.Accounting.Entities;

public class UserVendor
{
    public string UserId { get; set; } = string.Empty;
    public int VendorId { get; set; }
    public Vendor? Vendor { get; set; }
}
