using ERPSystem.Domain.Common;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Inventory.Entities;
using ERPSystem.Domain.POS.Enums;

namespace ERPSystem.Domain.POS.Entities;

public class PosOrder : AuditableEntity
{
    public string OrderNumber { get; set; } = string.Empty;             // رقم فريد
    public int SessionId { get; set; }
    public PosSession Session { get; set; } = null!;

    // المستودع المستخدم للصرف/الإرجاع (عند تفعيل تعدد المستودعات)
    public int? WarehouseId { get; set; }
    public Warehouse? Warehouse { get; set; }

    // العميل (اختياري)
    public int? CustomerId { get; set; }
    public Customer? Customer { get; set; }

    // التاريخ والوقت
    public DateTime OrderDate { get; set; }

    // المبالغ
    public decimal SubTotal { get; set; }               // الإجمالي قبل الضريبة والخصم
    public decimal DiscountAmount { get; set; }         // قيمة الخصم الإجمالي
    public decimal DiscountPercentage { get; set; }     // نسبة الخصم على الفاتورة
    public decimal TaxableAmount { get; set; }          // المبلغ الخاضع للضريبة
    public decimal TaxAmount { get; set; }              // قيمة الضريبة
    public decimal TotalAmount { get; set; }            // الإجمالي النهائي
    public decimal PaidAmount { get; set; }             // المبلغ المدفوع
    public decimal ChangeAmount { get; set; }           // الباقي (الفكة)
    public decimal RemainingAmount { get; set; }        // المبلغ المتبقي (للآجل)

    // الحالة والنوع
    public PosOrderStatus Status { get; set; }          // Draft, Completed, Refunded, PartiallyRefunded, Cancelled
    public PosOrderType Type { get; set; }              // Sale, Refund, CreditSale

    // مرجع المرتجع
    public int? OriginalOrderId { get; set; }           // الفاتورة الأصلية (في حالة المرتجع)
    public PosOrder? OriginalOrder { get; set; }

    // المزامنة
    public string? LocalId { get; set; }                // المعرف المحلي (للأوفلاين)
    public bool IsSynced { get; set; }
    public DateTime? SyncedAt { get; set; }

    // ملاحظات
    public string? Notes { get; set; }

    public ICollection<PosOrderLine> Lines { get; set; } = new List<PosOrderLine>();
    public ICollection<PosPayment> Payments { get; set; } = new List<PosPayment>();
    public ICollection<PosOrder> RefundOrders { get; set; } = new List<PosOrder>();
}
