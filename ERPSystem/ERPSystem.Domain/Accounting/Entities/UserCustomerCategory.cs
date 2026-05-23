using ERPSystem.Domain.Identity.Entities;

namespace ERPSystem.Domain.Accounting.Entities;

public class UserCustomerCategory
{
    public int Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public AppUser? User { get; set; }

    public int CustomerCategoryId { get; set; }
    public CustomerCategory? CustomerCategory { get; set; }
}
