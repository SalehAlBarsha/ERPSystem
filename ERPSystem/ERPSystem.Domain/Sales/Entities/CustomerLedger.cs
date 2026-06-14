using ERPSystem.Domain.Common;
using ERPSystem.Domain.Accounting.Entities;

namespace ERPSystem.Domain.Sales.Entities;

public class CustomerLedger : AuditableEntity
{
    public int CustomerId { get; set; }
    public Customer Customer { get; set; } = null!;
    
    public DateTime TransactionDate { get; set; }
    public string TransactionType { get; set; } = string.Empty; // Invoice, Payment, Refund, Clearing
    public string ReferenceNumber { get; set; } = string.Empty;
    public int? ReferenceId { get; set; }                      // ID الفاتورة أو السند
    
    public decimal Debit { get; set; }                         // مدين (قيمة الفاتورة)
    public decimal Credit { get; set; }                        // دائن (المسدد/المقاصة)
    public decimal RunningBalance { get; set; }                 // الرصيد التراكمي للعميل بعد الحركة
    
    public string? Notes { get; set; }
}
