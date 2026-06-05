using ERPSystem.Domain.Common;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.POS.Enums;

namespace ERPSystem.Domain.POS.Entities;

public class PosPayment : AuditableEntity
{
    public int OrderId { get; set; }
    public PosOrder Order { get; set; } = null!;
    public int PaymentMethodId { get; set; }
    public PaymentMethod PaymentMethod { get; set; } = null!;

    public decimal Amount { get; set; }                 // المبلغ المدفوع
    public DateTime PaymentDate { get; set; }
    public string? Reference { get; set; }              // رقم العملية / المرجع

    public PosPaymentType Type { get; set; }            // Payment, Refund, DebtCollection
    public string? Notes { get; set; }

    // للدفعات غير المخصصة (تحصيل ديون)
    public bool IsUnallocated { get; set; }
    public bool IsAllocated { get; set; }               // هل تم تخصيصها من المحاسب؟

    public int? SessionId { get; set; }
    public PosSession? Session { get; set; }
}
