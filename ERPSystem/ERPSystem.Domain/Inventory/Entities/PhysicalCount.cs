using ERPSystem.Domain.Common;
using ERPSystem.Domain.Inventory.Enums;

namespace ERPSystem.Domain.Inventory.Entities;

public class PhysicalCount : AuditableEntity
{
    public string CountNumber { get; set; } = string.Empty;
    public int WarehouseId { get; set; }
    public Warehouse Warehouse { get; set; } = null!;
    public DateTime CountDate { get; set; } = DateTime.Now;
    public PhysicalCountStatus Status { get; set; } = PhysicalCountStatus.Draft;
    public string? Description { get; set; }
    public string? Notes { get; set; }

    public DateTime? ApprovedAt { get; set; }
    public string? ApprovedBy { get; set; }

    public int? AdjustmentMovementId { get; set; }
    public InventoryMovement? AdjustmentMovement { get; set; }

    public ICollection<PhysicalCountLine> Lines { get; set; } = new List<PhysicalCountLine>();
}
