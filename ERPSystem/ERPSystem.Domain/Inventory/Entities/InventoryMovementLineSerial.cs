namespace ERPSystem.Domain.Inventory.Entities;

public class InventoryMovementLineSerial
{
    public int InventoryMovementLineId { get; set; }
    public InventoryMovementLine InventoryMovementLine { get; set; } = null!;
    
    public int ItemSerialId { get; set; }
    public ItemSerial ItemSerial { get; set; } = null!;
}
