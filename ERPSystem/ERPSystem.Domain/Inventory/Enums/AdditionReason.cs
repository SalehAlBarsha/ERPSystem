namespace ERPSystem.Domain.Inventory.Enums;

public enum AdditionReason
{
    Purchase,              // شراء
    SalesReturn,           // مرتد مبيعات
    Gift,                  // هدية/عينة
    InternalReturn,        // مردود داخلي
    InternalManufacturing, // تصنيع داخلي
    OverageAdjustment,     // تسوية فائض
    OpeningBalance         // رصيد افتتاحي
}
