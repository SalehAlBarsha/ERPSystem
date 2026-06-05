using ERPSystem.Domain.POS.Enums;
using System;

namespace ERPSystem.Application.POS.DTOs;

public class PosCashMovementDto
{
    public int Id { get; set; }
    public int SessionId { get; set; }
    public string SessionNumber { get; set; } = string.Empty;

    public PosCashMovementType Type { get; set; }
    public string TypeName => Type switch
    {
        PosCashMovementType.CashIn => "إدخال عهدة",
        PosCashMovementType.CashOut => "مصروفات",
        PosCashMovementType.CashDrop => "سحب / توريد للخزنة",
        PosCashMovementType.PettyCash => "نثريات",
        _ => ""
    };

    public decimal Amount { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string? Reference { get; set; }
    public string? Notes { get; set; }
    public DateTime MovementDate { get; set; }

    public int PerformedByUserId { get; set; }
    public string PerformedByUserName { get; set; } = string.Empty;
}
