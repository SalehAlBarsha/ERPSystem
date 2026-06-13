using System.Collections.Generic;
using ERPSystem.Application.Common.Excel;

namespace ERPSystem.Application.Inventory.ItemCategories.DTOs;

public class ParsedItemCategoryDto : ParsedDtoBase
{
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string? ParentCode { get; set; }
    public bool IsActive { get; set; } = true;

    public string ExistingNameAr { get; set; } = string.Empty;
    public string ExistingNameEn { get; set; } = string.Empty;
    public string? ExistingParentCode { get; set; }
    public bool ExistingIsActive { get; set; }
}
