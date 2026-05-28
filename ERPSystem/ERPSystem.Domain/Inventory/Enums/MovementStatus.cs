namespace ERPSystem.Domain.Inventory.Enums;

public enum MovementStatus
{
    Draft,      // مسودة - قابلة للتعديل والحذف
    Pending,    // معلقة - في انتظار قبول (للتحويلات)
    Approved,   // معتمدة - تم تنفيذها وتحديث الأرصدة
    Posted,     // مرحلة - تم إنشاء القيد المحاسبي
    Rejected,   // مرفوضة (للتحويلات)
    Cancelled   // ملغاة
}
