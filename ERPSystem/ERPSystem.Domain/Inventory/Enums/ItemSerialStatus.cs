namespace ERPSystem.Domain.Inventory.Enums;

public enum ItemSerialStatus
{
    Available,  // متوفر في المستودع
    Issued,     // منصرف (مباع أو مستخدم)
    Damaged,    // تالف
    Reserved,   // محجوز لطلبيات معلقة
    Returned,   // جهاز مرتجع
    TradeIn,    // جهاز مستعمل مشترى
    InWarrantyService // في صيانة الضمان
}

