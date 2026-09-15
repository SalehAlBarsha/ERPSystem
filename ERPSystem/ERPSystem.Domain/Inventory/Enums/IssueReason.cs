namespace ERPSystem.Domain.Inventory.Enums;

public enum IssueReason
{
    Sales,              // صرف للمبيعات
    Production,         // صرف للإنتاج
    Administrative,     // صرف إداري/مكتبي
    PurchaseReturn,     // مرتد مشتريات
    ShortageAdjustment, // تسوية عجز
    Damage,             // تلف
    Expiry,             // انتهاء صلاحية
    Scrap,              // خردة / هالك
    Theft,              // سرقة / فقدان
    Other               // أخرى
}
