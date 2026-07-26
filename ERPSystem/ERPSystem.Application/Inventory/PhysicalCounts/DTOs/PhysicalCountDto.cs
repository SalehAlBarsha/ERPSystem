using ERPSystem.Domain.Inventory.Enums;

namespace ERPSystem.Application.Inventory.PhysicalCounts.DTOs;

public class PhysicalCountDto
{
    public int Id { get; set; }
    public string CountNumber { get; set; } = string.Empty;
    public int WarehouseId { get; set; }
    public string WarehouseName { get; set; } = string.Empty;
    public DateTime CountDate { get; set; }
    public PhysicalCountStatus Status { get; set; }
    public string StatusName => Status switch
    {
        PhysicalCountStatus.Draft => "مسودة",
        PhysicalCountStatus.InProgress => "جاري الجرد",
        PhysicalCountStatus.Completed => "مكتمل الجرد",
        PhysicalCountStatus.Approved => "معتمد",
        PhysicalCountStatus.Cancelled => "ملغى",
        _ => Status.ToString()
    };
    public string? Description { get; set; }
    public string? Notes { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public string? ApprovedBy { get; set; }
    public int? AdjustmentMovementId { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? CreatedBy { get; set; }
    public List<PhysicalCountLineDto> Lines { get; set; } = new List<PhysicalCountLineDto>();

    public int TotalItemsCount => Lines.Count;
    public decimal TotalVarianceCount => Lines.Sum(l => l.DifferenceQuantity);
}

public class PhysicalCountLineDto
{
    public int Id { get; set; }
    public int ItemId { get; set; }
    public string ItemCode { get; set; } = string.Empty;
    public string ItemName { get; set; } = string.Empty;
    public string UOMName { get; set; } = string.Empty;
    public decimal SystemQuantity { get; set; }
    public decimal CountedQuantity { get; set; }
    public decimal DifferenceQuantity { get; set; }
    public decimal UnitCost { get; set; }
    public decimal DifferenceValue { get; set; }
    public string? Notes { get; set; }
    public int? ItemBatchId { get; set; }
    public string? BatchNumber { get; set; }
}

public class PhysicalCountLineInput
{
    public int ItemId { get; set; }
    public decimal CountedQuantity { get; set; }
    public string? Notes { get; set; }
    public int? ItemBatchId { get; set; }
}
