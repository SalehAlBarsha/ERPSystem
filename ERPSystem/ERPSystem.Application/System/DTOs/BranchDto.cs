namespace ERPSystem.Application.System.DTOs;

public class BranchDto
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string? NameEn { get; set; }
    public bool IsActive { get; set; }

    public int? CostCenterId { get; set; }
    public string? CostCenterName { get; set; }

    public int? DefaultWarehouseId { get; set; }
    public string? DefaultWarehouseName { get; set; }

    public int RevenueAccountId { get; set; }
    public string RevenueAccountName { get; set; } = string.Empty;

    public int CostOfGoodsAccountId { get; set; }
    public string CostOfGoodsAccountName { get; set; } = string.Empty;

    public int InventoryAccountId { get; set; }
    public string InventoryAccountName { get; set; } = string.Empty;

    public int? TaxAccountId { get; set; }
    public string? TaxAccountName { get; set; }

    public int? DiscountAccountId { get; set; }
    public string? DiscountAccountName { get; set; }

    public int? CustomerReceivableAccountId { get; set; }
    public string? CustomerReceivableAccountName { get; set; }
}
