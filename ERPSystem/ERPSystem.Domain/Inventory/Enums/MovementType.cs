namespace ERPSystem.Domain.Inventory.Enums;

public enum MovementType
{
    GoodsReceipt,       // إذن استلام
    StockAddition,      // إذن إضافة
    GoodsIssue,         // إذن صرف
    StockTransfer,      // تحويل مخزني
    PurchaseReturn,     // مرتد مشتريات
    SalesReturn,        // مرتد مبيعات
    ShortageAdjustment, // تسوية عجز
    OverageAdjustment,  // تسوية فائض
    OpeningBalance,     // رصيد افتتاحي
    StockAdjustment     // تسوية جردية (تشمل عجز وزيادة معاً في إذن واحد)
}
