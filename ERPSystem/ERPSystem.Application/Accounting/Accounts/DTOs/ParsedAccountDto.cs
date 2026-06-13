using System.Collections.Generic;
using ERPSystem.Application.Common.Excel;

namespace ERPSystem.Application.Accounting.Accounts.DTOs;

public class ParsedAccountDto : ParsedDtoBase
{
    public string AccountCode { get; set; } = string.Empty;
    public string AccountNameAr { get; set; } = string.Empty;
    public string AccountNameEn { get; set; } = string.Empty;
    public string AccountType { get; set; } = string.Empty;
    public string AccountNature { get; set; } = string.Empty;
    public string? ParentCode { get; set; }
    public bool IsSummary { get; set; }
    public decimal OpeningBalance { get; set; }

    public string ExistingAccountNameAr { get; set; } = string.Empty;
    public string ExistingAccountNameEn { get; set; } = string.Empty;
    public string ExistingAccountType { get; set; } = string.Empty;
    public string ExistingAccountNature { get; set; } = string.Empty;
    public string? ExistingParentCode { get; set; }
    public bool ExistingIsSummary { get; set; }
    public decimal ExistingOpeningBalance { get; set; }
}
