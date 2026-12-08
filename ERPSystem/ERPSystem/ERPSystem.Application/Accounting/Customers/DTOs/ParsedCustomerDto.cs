using ERPSystem.Application.Common.Excel;

namespace ERPSystem.Application.Accounting.Customers.DTOs;

public class ParsedCustomerDto : ParsedDtoBase
{
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? SecondaryPhone { get; set; }
    public string? Email { get; set; }
    public string? Address { get; set; }
    public string? TaxNumber { get; set; }
    public string? IdNumber { get; set; }
    public string? CategoryName { get; set; }
    public string? AccountCode { get; set; }
    public decimal CreditLimit { get; set; }
    public int Points { get; set; }
    public bool IsActive { get; set; } = true;

    public string ExistingNameAr { get; set; } = string.Empty;
    public string? ExistingPhone { get; set; }
    public string? ExistingCategoryName { get; set; }
    public string? ExistingAccountCode { get; set; }
    public decimal ExistingCreditLimit { get; set; }
}
