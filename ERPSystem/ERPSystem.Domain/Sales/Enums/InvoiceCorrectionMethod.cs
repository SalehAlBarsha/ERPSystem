namespace ERPSystem.Domain.Sales.Enums;

public enum InvoiceCorrectionMethod
{
    CancelAndRecreate,      // إلغاء الفاتورة بالكامل (Storno) وإعادة الإنشاء
    AdjustDifference,       // قيد تسوية بفارق القيم فقط
    ModifyDirectly          // التعديل على القيود الحالية
}
