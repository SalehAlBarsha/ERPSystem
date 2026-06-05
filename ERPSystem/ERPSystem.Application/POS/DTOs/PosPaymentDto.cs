using ERPSystem.Domain.POS.Enums;
using System;

namespace ERPSystem.Application.POS.DTOs;

public class PosPaymentDto
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public string? OrderNumber { get; set; }
    public int PaymentMethodId { get; set; }
    public string PaymentMethodName { get; set; } = string.Empty;
    public string PaymentMethodCode { get; set; } = string.Empty;

    public decimal Amount { get; set; }
    public DateTime PaymentDate { get; set; }
    public string? Reference { get; set; }

    public PosPaymentType Type { get; set; }
    public string TypeName => Type switch
    {
        PosPaymentType.Payment => "سداد فاتورة",
        PosPaymentType.Refund => "مرتجع دفعة",
        PosPaymentType.DebtCollection => "تحصيل دين عميل",
        _ => ""
    };

    public string? Notes { get; set; }
    public bool IsUnallocated { get; set; }
    public bool IsAllocated { get; set; }
}
