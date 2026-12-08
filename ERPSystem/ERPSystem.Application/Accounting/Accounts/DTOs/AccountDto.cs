using ERPSystem.Domain.Accounting.Enums;

namespace ERPSystem.Application.Accounting.Accounts.DTOs;

public class AccountDto
{
    public int Id { get; set; }
    public string AccountCode { get; set; } = string.Empty;
    public string AccountNameAr { get; set; } = string.Empty;
    public string AccountNameEn { get; set; } = string.Empty;
    public AccountType AccountType { get; set; }
    public AccountNature AccountNature { get; set; }
    public int? ParentAccountId { get; set; }
    public int Level { get; set; }
    public bool IsActive { get; set; }
    public bool IsSummary { get; set; }
    public decimal OpeningBalance { get; set; }
    public CashFlowCategory CashFlowCategory { get; set; }
}
