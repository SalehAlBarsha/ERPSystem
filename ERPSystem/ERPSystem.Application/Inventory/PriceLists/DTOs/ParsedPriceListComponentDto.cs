using ERPSystem.Application.Common.Excel;

namespace ERPSystem.Application.Inventory.PriceLists.DTOs;

public class ParsedPriceListComponentDto : ParsedDtoBase
{
    public string ParentItemCode { get; set; } = string.Empty;
    public string ComponentItemCode { get; set; } = string.Empty;
    public string QuantityStr { get; set; } = string.Empty;
    
    // Parsed and lookup values
    public decimal Quantity { get; set; }
    public string ParentItemName { get; set; } = string.Empty;
    public string ComponentItemName { get; set; } = string.Empty;
    
    // Db mapping IDs
    public int ParentItemId { get; set; }
    public int ComponentItemId { get; set; }
}
