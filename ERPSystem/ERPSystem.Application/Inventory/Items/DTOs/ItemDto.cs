using ERPSystem.Domain.Inventory.Enums;

namespace ERPSystem.Application.Inventory.Items.DTOs;

public class ItemDto
{
    public int Id { get; set; }
    public string ItemCode { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? Barcode { get; set; }
    public ItemType ItemType { get; set; }
    public string ItemTypeName => ItemType switch
    {
        ItemType.RawMaterial => "مواد خام",
        ItemType.FinishedProduct => "منتجات تامة",
        ItemType.SparePart => "قطع غيار",
        ItemType.OfficeSupply => "مستلزمات مكتبية",
        ItemType.Service => "خدمات",
        _ => ""
    };

    public int? CategoryId { get; set; }
    public string? CategoryName { get; set; }

    public int PrimaryUOMId { get; set; }
    public string PrimaryUOMCode { get; set; } = string.Empty;
    public string PrimaryUOMName { get; set; } = string.Empty;
    public int? SecondaryUOMId { get; set; }
    public string? SecondaryUOMCode { get; set; }
    public string? SecondaryUOMName { get; set; }
    public decimal ConversionFactor { get; set; }

    public decimal MinStock { get; set; }
    public decimal ReorderPoint { get; set; }
    public decimal ReorderQuantity { get; set; }
    public decimal MaxStock { get; set; }

    public CostingMethod CostingMethod { get; set; }
    public decimal CurrentCost { get; set; }
    public decimal LastPurchaseCost { get; set; }

    public bool IsActive { get; set; }
    public bool TrackInventory { get; set; }
    public bool IsBatchTracked { get; set; }
    public bool IsSerialTracked { get; set; }

    // Aggregated balance across all warehouses
    public decimal TotalQuantity { get; set; }
    public decimal TotalValue { get; set; }

    // Multiple barcodes
    public List<ItemBarcodeDto> Barcodes { get; set; } = new();

    // Per-warehouse balances
    public List<ItemBalanceDto> WarehouseBalances { get; set; } = new();

    public override bool Equals(object? obj) => obj is ItemDto other && Id > 0 && other.Id == Id;
    public override int GetHashCode() => Id > 0 ? Id.GetHashCode() : base.GetHashCode();
}

public class ItemBarcodeDto
{
    public int Id { get; set; }
    public string Barcode { get; set; } = string.Empty;
    public int? UnitOfMeasureId { get; set; }
    public string? UnitOfMeasureName { get; set; }
    public string? Description { get; set; }
}

public class ItemBalanceDto
{
    public int WarehouseId { get; set; }
    public string WarehouseName { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    public decimal ReservedQuantity { get; set; }
    public decimal AvailableQuantity => Quantity - ReservedQuantity;
    public decimal AverageCost { get; set; }
    public decimal TotalValue { get; set; }
}

public class ParsedLineDto
{
    public int ItemId { get; set; }
    public string ItemCode { get; set; } = string.Empty;
    public string ItemName { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public string Notes { get; set; } = string.Empty;
    public bool IsBatchTracked { get; set; }
    public bool IsSerialTracked { get; set; }
}

public class ItemBatchDetailDto
{
    public int Id { get => BatchId; set => BatchId = value; }
    public int BatchId { get; set; }
    public string BatchNumber { get; set; } = string.Empty;
    public int ItemId { get; set; }
    public string ItemCode { get; set; } = string.Empty;
    public string ItemName { get; set; } = string.Empty;
    public int WarehouseId { get; set; }
    public string WarehouseName { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    public decimal ReservedQuantity { get; set; }
    public DateTime? ManufactureDate { get; set; }
    public DateTime? ExpiryDate { get; set; }
    public bool IsFrozen { get; set; }
}

public class ItemSerialDetailDto
{
    public int Id { get => SerialId; set => SerialId = value; }
    public int SerialId { get; set; }
    public string SerialNumber { get; set; } = string.Empty;
    public int ItemId { get; set; }
    public string ItemCode { get; set; } = string.Empty;
    public string ItemName { get; set; } = string.Empty;
    public int WarehouseId { get; set; }
    public string? WarehouseName { get; set; }
    public ItemSerialStatus Status { get; set; }
    public string StatusName { get; set; } = string.Empty;
    public decimal Cost { get; set; }
    public string? BatchNumber { get; set; }
    public DateTime? WarrantyExpirationDate { get; set; }
}

public class UpdateSerialWarrantyDto
{
    public DateTime? WarrantyExpirationDate { get; set; }
}
