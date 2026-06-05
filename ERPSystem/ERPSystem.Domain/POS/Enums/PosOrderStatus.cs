namespace ERPSystem.Domain.POS.Enums;

public enum PosOrderStatus
{
    Draft,              // مسودة
    Completed,          // مكتملة مدفوعة
    Refunded,           // مرتجعة بالكامل
    PartiallyRefunded,  // مرتجعة جزئياً
    Cancelled           // ملغية
}
