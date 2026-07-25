using ERPSystem.Domain.Common;
using ERPSystem.Domain.Inventory.Enums;

namespace ERPSystem.Domain.Inventory.Entities;

public class Item : AuditableEntity
{
    public string ItemCode { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? Barcode { get; set; }

    public ItemType ItemType { get; set; }

    // Classification
    public int? CategoryId { get; set; }
    public ItemCategory? Category { get; set; }

    // Units of Measure (§1.3)
    public int PrimaryUOMId { get; set; }
    public UnitOfMeasure PrimaryUOM { get; set; } = null!;
    public int? SecondaryUOMId { get; set; }
    public UnitOfMeasure? SecondaryUOM { get; set; }
    public decimal ConversionFactor { get; set; } = 1; // e.g. 1 Box = 12 Pieces

    // Reorder Points (§14)
    public decimal MinStock { get; set; }
    public decimal ReorderPoint { get; set; }
    public decimal ReorderQuantity { get; set; }
    public decimal MaxStock { get; set; }

    // Costing
    public CostingMethod CostingMethod { get; set; } = CostingMethod.WeightedAverage;
    public decimal CurrentCost { get; set; }
    public decimal LastPurchaseCost { get; set; }

    public bool IsActive { get; set; } = true;
    public bool TrackInventory { get; set; } = true;
    public bool IsBatchTracked { get; set; } = false;
    public bool IsSerialTracked { get; set; } = false;
    public int WarrantyPeriodMonths { get; set; }         // مدة الضمان بالأشهر (مثال: 12، 24)
    public ICollection<ItemBarcode> Barcodes { get; set; } = new List<ItemBarcode>();
    public ICollection<ItemComponent> Components { get; set; } = new List<ItemComponent>();
    public ICollection<ItemWarehouseBalance> WarehouseBalances { get; set; } = new List<ItemWarehouseBalance>();
    public ICollection<ItemSerial> Serials { get; set; } = new List<ItemSerial>();
    public ICollection<ItemBatch> Batches { get; set; } = new List<ItemBatch>();
}

