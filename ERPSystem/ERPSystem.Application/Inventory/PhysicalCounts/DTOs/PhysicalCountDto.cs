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

    private int? _totalItemsCount;
    private decimal? _totalVarianceCount;
    public int TotalItemsCount
    {
        get => Lines.Count > 0 ? Lines.Count : (_totalItemsCount ?? 0);
        set => _totalItemsCount = value;
    }
    public decimal TotalVarianceCount
    {
        get => Lines.Count > 0 ? Lines.Sum(l => l.DifferenceQuantity) : (_totalVarianceCount ?? 0m);
        set => _totalVarianceCount = value;
    }
    public decimal TotalShortageQuantity => Lines.Where(l => l.DifferenceQuantity < 0).Sum(l => Math.Abs(l.DifferenceQuantity));
    public decimal TotalShortageValue => Lines.Where(l => l.DifferenceQuantity < 0).Sum(l => Math.Abs(l.DifferenceValue));
    public decimal TotalOverageQuantity => Lines.Where(l => l.DifferenceQuantity > 0).Sum(l => l.DifferenceQuantity);
    public decimal TotalOverageValue => Lines.Where(l => l.DifferenceQuantity > 0).Sum(l => l.DifferenceValue);
    public decimal NetVarianceValue => Lines.Sum(l => l.DifferenceValue);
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
    public decimal DifferenceQuantity => CountedQuantity - SystemQuantity;
    public decimal UnitCost { get; set; }
    public decimal DifferenceValue => DifferenceQuantity * UnitCost;
    public string DifferenceType => DifferenceQuantity < 0 ? "عجز" : (DifferenceQuantity > 0 ? "زيادة" : "مطابق");
    public string? Notes { get; set; }
    public int? ItemBatchId { get; set; }
    public string? BatchNumber { get; set; }
}

public class PhysicalCountLineInput
{
    public int ItemId { get; set; }
    public decimal CountedQuantity { get; set; }
    public decimal? UnitCost { get; set; }
    public string? Notes { get; set; }
    public int? ItemBatchId { get; set; }
}
