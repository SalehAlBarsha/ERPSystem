using System.Collections.Generic;

namespace ERPSystem.Application.Inventory.ItemCategories.DTOs;

public class ParsedItemCategoryDto
{
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string? ParentCode { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsValid { get; set; } = true;
    public List<string> ValidationErrors { get; set; } = new();
}
