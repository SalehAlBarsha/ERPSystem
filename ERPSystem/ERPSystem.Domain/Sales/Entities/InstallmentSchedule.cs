using ERPSystem.Domain.Common;
using ERPSystem.Domain.Sales.Enums;
using ERPSystem.Domain.POS.Entities;

namespace ERPSystem.Domain.Sales.Entities;

public class InstallmentSchedule : AuditableEntity
{
    public int SalesInvoiceId { get; set; }
    public SalesInvoice SalesInvoice { get; set; } = null!;
    
    public int InstallmentNumber { get; set; }
    public DateTime DueDate { get; set; }
    public decimal Amount { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal RemainingAmount => Amount - PaidAmount;
    public InstallmentStatus Status { get; set; } = InstallmentStatus.Pending;
    public DateTime? PaidDate { get; set; }
    
    // ربط الدفع من خلال مديول الـ POS (تحصيل دين أو قسط)
    public int? PosPaymentId { get; set; }
    public PosPayment? PosPayment { get; set; }
    
    public string? Notes { get; set; }
}
