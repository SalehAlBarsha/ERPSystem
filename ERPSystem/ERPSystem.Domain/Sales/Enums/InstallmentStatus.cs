namespace ERPSystem.Domain.Sales.Enums;

public enum InstallmentStatus
{
    Pending,            // لم يحن موعدها
    Due,                // مستحقة
    Paid,               // مدفوعة بالكامل
    PartiallyPaid,      // مدفوعة جزئياً
    Overdue,            // متأخرة
    Waived              // معفاة
}
