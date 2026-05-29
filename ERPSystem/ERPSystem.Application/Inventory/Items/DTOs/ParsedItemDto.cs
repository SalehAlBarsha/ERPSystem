using System.Collections.Generic;

namespace ERPSystem.Application.Inventory.Items.DTOs;

public class ParsedItemDto
{
    public string ItemCode { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? Barcode { get; set; }
    public string ItemType { get; set; } = "منتجات تامة";
    public string? CategoryName { get; set; }
    public string PrimaryUOMCode { get; set; } = string.Empty;
    public string? SecondaryUOMCode { get; set; }
    public decimal ConversionFactor { get; set; } = 1;
    public decimal ReorderPoint { get; set; }
    public decimal ReorderQuantity { get; set; }
    public decimal MaxStock { get; set; }
    public bool TrackInventory { get; set; } = true;
    public bool IsBatchTracked { get; set; }
    public bool IsSerialTracked { get; set; }

    public bool IsValid { get; set; } = true;
    public List<string> ValidationErrors { get; set; } = new();

    public bool IsUpdate { get; set; }
    public string ExistingNameAr { get; set; } = string.Empty;
    public string ExistingNameEn { get; set; } = string.Empty;
    public string? ExistingBarcode { get; set; }
    public string ExistingItemType { get; set; } = string.Empty;
    public string? ExistingCategoryName { get; set; }
    public string ExistingPrimaryUOMCode { get; set; } = string.Empty;
    public string? ExistingSecondaryUOMCode { get; set; }
    public decimal ExistingConversionFactor { get; set; }
    public bool ExistingTrackInventory { get; set; }
    public bool ExistingIsBatchTracked { get; set; }
    public bool ExistingIsSerialTracked { get; set; }
}
