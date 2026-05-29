using System.Collections.Generic;

namespace ERPSystem.Application.Accounting.Accounts.DTOs;

public class ParsedAccountDto
{
    public string AccountCode { get; set; } = string.Empty;
    public string AccountNameAr { get; set; } = string.Empty;
    public string AccountNameEn { get; set; } = string.Empty;
    public string AccountType { get; set; } = string.Empty;
    public string AccountNature { get; set; } = string.Empty;
    public string? ParentCode { get; set; }
    public bool IsSummary { get; set; }
    public decimal OpeningBalance { get; set; }
    public bool IsValid { get; set; } = true;
    public List<string> ValidationErrors { get; set; } = new();
}
