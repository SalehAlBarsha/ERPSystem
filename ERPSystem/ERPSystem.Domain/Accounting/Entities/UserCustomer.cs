namespace ERPSystem.Domain.Accounting.Entities;

public class UserCustomer
{
    public string UserId { get; set; } = string.Empty;
    public int CustomerId { get; set; }
    public Customer? Customer { get; set; }
}
