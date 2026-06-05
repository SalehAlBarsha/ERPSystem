using ERPSystem.Domain.Common;
using ERPSystem.Domain.Inventory.Entities;

namespace ERPSystem.Domain.POS.Entities;

public class PosConfigWarehouse : BaseEntity
{
    public int PosConfigId { get; set; }
    public PosConfig PosConfig { get; set; } = null!;
    public int WarehouseId { get; set; }
    public Warehouse Warehouse { get; set; } = null!;
    public bool IsDefault { get; set; }
}
