namespace ERPSystem.Domain.Accounting.Entities;

public class UserBank
{
    public string UserId { get; set; } = string.Empty;
    public int BankId { get; set; }
    public Bank? Bank { get; set; }
}
