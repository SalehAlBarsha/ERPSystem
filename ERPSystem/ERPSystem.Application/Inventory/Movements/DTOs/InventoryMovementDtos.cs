using ERPSystem.Domain.Inventory.Enums;

namespace ERPSystem.Application.Inventory.Movements.DTOs;

public class InventoryMovementDto
{
    public int Id { get; set; }
    public string MovementNumber { get; set; } = string.Empty;
    public MovementType MovementType { get; set; }
    public string MovementTypeName => MovementType switch
    {
        MovementType.GoodsReceipt => "إذن استلام",
        MovementType.StockAddition => "إذن إضافة",
        MovementType.GoodsIssue => "إذن صرف",
        MovementType.StockTransfer => "تحويل مخزني",
        MovementType.PurchaseReturn => "مرتد مشتريات",
        MovementType.SalesReturn => "مرتد مبيعات",
        MovementType.ShortageAdjustment => "تسوية عجز",
        MovementType.OverageAdjustment => "تسوية فائض",
        MovementType.OpeningBalance => "رصيد افتتاحي",
        MovementType.StockAdjustment => "تسوية جردية",
        _ => ""
    };
    public MovementStatus Status { get; set; }
    public string StatusName => Status switch
    {
        MovementStatus.Draft => "مسودة",
        MovementStatus.Pending => "في الانتظار",
        MovementStatus.Approved => "معتمد",
        MovementStatus.Posted => "مُرحّل",
        MovementStatus.Rejected => "مرفوض",
        MovementStatus.Cancelled => "ملغى",
        _ => ""
    };
    public DateTime MovementDate { get; set; }
    public string? Description { get; set; }
    public string? Reference { get; set; }

    public int WarehouseId { get; set; }
    public string WarehouseName { get; set; } = string.Empty;
    public int? DestinationWarehouseId { get; set; }
    public string? DestinationWarehouseName { get; set; }

    public string? BinLocation { get; set; }
    public string? DestinationBinLocation { get; set; }

    public IssueReason? IssueReason { get; set; }
    public AdditionReason? AdditionReason { get; set; }

    public int? VendorId { get; set; }
    public string? VendorName { get; set; }
    public int? CustomerId { get; set; }
    public string? CustomerName { get; set; }

    public int? JournalEntryId { get; set; }
    public string? JournalEntryNumber { get; set; }

    public int? CostCenterId { get; set; }
    public string? CostCenterName { get; set; }

    public DateTime? ApprovedAt { get; set; }
    public string? ApprovedBy { get; set; }
    public DateTime? RejectedAt { get; set; }
    public string? RejectedBy { get; set; }
    public string? RejectionReason { get; set; }

    public decimal TotalQuantity { get; set; }
    public decimal TotalCost { get; set; }

    public DateTime CreatedAt { get; set; }
    public string? CreatedBy { get; set; }

    public List<InventoryMovementLineDto> Lines { get; set; } = new();
}

public class InventoryMovementLineDto
{
    public int Id { get; set; }
    public int ItemId { get; set; }
    public string ItemCode { get; set; } = string.Empty;
    public string ItemName { get; set; } = string.Empty;
    public string UOMName { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    public decimal UnitCost { get; set; }
    public decimal TotalCost { get; set; }
    public string? BinLocation { get; set; }
    public int LineOrder { get; set; }
    public string? Notes { get; set; }

    // Batch and Serial Tracking fields
    public int? ItemBatchId { get; set; }
    public string? BatchNumber { get; set; }
    public DateTime? ExpiryDate { get; set; }
    public List<string> SerialNumbers { get; set; } = new();

    // Unit of Measure
    public int? UnitOfMeasureId { get; set; }

    // Mixed adjustment direction: true = shortage (عجز), false = overage (فائض)
    public bool IsShortage { get; set; } = true;
}

public class InventoryMovementLineInput
{
    public int ItemId { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitCost { get; set; }
    public string? BinLocation { get; set; }
    public string? Notes { get; set; }

    // Unit of Measure selection
    public int? UnitOfMeasureId { get; set; }

    // Batch details for creation
    public string? BatchNumber { get; set; }
    public DateTime? ExpiryDate { get; set; }
    public DateTime? ManufactureDate { get; set; }

    // Serial numbers for creation
    public List<string> SerialNumbers { get; set; } = new();

    // For mixed adjustments (true = عجز / shortage, false = زيادة / overage)
    public bool IsShortage { get; set; } = true;
}

