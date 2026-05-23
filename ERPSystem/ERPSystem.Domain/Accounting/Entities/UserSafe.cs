namespace ERPSystem.Domain.Accounting.Entities;

public class UserSafe
{
    public string UserId { get; set; } = string.Empty;
    public int SafeId { get; set; }
    public Safe? Safe { get; set; }
}
