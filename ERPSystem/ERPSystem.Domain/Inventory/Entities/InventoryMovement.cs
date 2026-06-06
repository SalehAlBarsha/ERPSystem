using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Common;
using ERPSystem.Domain.Inventory.Enums;

namespace ERPSystem.Domain.Inventory.Entities;

public class InventoryMovement : AuditableEntity
{
    public string MovementNumber { get; set; } = string.Empty;
    public MovementType MovementType { get; set; }
    public MovementStatus Status { get; set; } = MovementStatus.Draft;
    public DateTime MovementDate { get; set; }
    public string? Description { get; set; }
    public string? Reference { get; set; }

    // Primary warehouse (source for transfers)
    public int WarehouseId { get; set; }
    public Warehouse Warehouse { get; set; } = null!;

    // Destination warehouse (transfers only)
    public int? DestinationWarehouseId { get; set; }
    public Warehouse? DestinationWarehouse { get; set; }

    // Optional Bin Locations
    public string? BinLocation { get; set; }
    public string? DestinationBinLocation { get; set; }

    // Movement reasons
    public IssueReason? IssueReason { get; set; }
    public AdditionReason? AdditionReason { get; set; }

    // Future integration with Purchases/Sales modules
    public int? PurchaseOrderId { get; set; }
    public int? SalesOrderId { get; set; }

    // Vendor/Customer (for returns)
    public int? VendorId { get; set; }
    public Vendor? Vendor { get; set; }
    public int? CustomerId { get; set; }
    public Customer? Customer { get; set; }

    // Journal Entry
    public int? JournalEntryId { get; set; }
    public JournalEntry? JournalEntry { get; set; }

    // Cost Center
    public int? CostCenterId { get; set; }
    public CostCenter? CostCenter { get; set; }

    // Approval
    public DateTime? ApprovedAt { get; set; }
    public string? ApprovedBy { get; set; }

    // Transfer rejection workflow
    public DateTime? RejectedAt { get; set; }
    public string? RejectedBy { get; set; }
    public string? RejectionReason { get; set; }

    // Lines
    public ICollection<InventoryMovementLine> Lines { get; set; } = new List<InventoryMovementLine>();
}
