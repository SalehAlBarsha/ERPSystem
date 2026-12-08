using ERPSystem.Application.Common.Excel;

namespace ERPSystem.Application.Accounting.Vendors.DTOs;

public class ParsedVendorDto : ParsedDtoBase
{
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Address { get; set; }
    public string? TaxNumber { get; set; }
    public string? CategoryName { get; set; }
    public string? AccountCode { get; set; }
    public bool IsActive { get; set; } = true;

    public string ExistingNameAr { get; set; } = string.Empty;
    public string? ExistingPhone { get; set; }
    public string? ExistingCategoryName { get; set; }
    public string? ExistingAccountCode { get; set; }
}
