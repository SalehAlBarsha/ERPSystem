namespace ERPSystem.Domain.Inventory.Enums;

public enum PhysicalCountStatus
{
    Draft,          // مسودة
    InProgress,     // جاري الجرد
    Completed,      // متم الجرد
    Approved,       // معتمد (تم إنشاء حركة التسوية والتأثير على المخزون)
    Cancelled       // ملغى
}
