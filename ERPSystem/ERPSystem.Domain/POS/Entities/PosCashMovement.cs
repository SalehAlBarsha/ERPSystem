using ERPSystem.Domain.Common;
using ERPSystem.Domain.Identity.Entities;
using ERPSystem.Domain.POS.Enums;

namespace ERPSystem.Domain.POS.Entities;

public class PosCashMovement : AuditableEntity
{
    public int SessionId { get; set; }
    public PosSession Session { get; set; } = null!;

    public PosCashMovementType Type { get; set; }       // CashIn, CashOut, CashDrop, PettyCash
    public decimal Amount { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string? Reference { get; set; }
    public string? Notes { get; set; }
    public DateTime MovementDate { get; set; }

    // الموظف المسؤول
    public int PerformedByUserId { get; set; }
    public AppUser PerformedByUser { get; set; } = null!;
}
