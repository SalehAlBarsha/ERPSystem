namespace ERPSystem.Domain.Accounting.Entities;

public class UserAccount
{
    public string UserId { get; set; } = string.Empty;
    public int AccountId { get; set; }
    public Account? Account { get; set; }
}
