namespace ERPSystem.Application.Inventory.Warehouses.DTOs;

public class WarehouseDto
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string? Address { get; set; }
    public bool IsActive { get; set; }
    public int? InventoryAccountId { get; set; }
    public string? InventoryAccountName { get; set; }
}
