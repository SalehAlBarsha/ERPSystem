using ERPSystem.Domain.System.Entities;

namespace ERPSystem.Domain.Identity.Entities;

public class UserBranch
{
    public int UserId { get; set; }
    public AppUser User { get; set; } = null!;
    
    public int BranchId { get; set; }
    public Branch Branch { get; set; } = null!;
}
