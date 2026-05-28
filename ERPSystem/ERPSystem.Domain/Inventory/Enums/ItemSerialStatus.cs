namespace ERPSystem.Domain.Inventory.Enums;

public enum ItemSerialStatus
{
    Available,  // متوفر في المستودع
    Issued,     // منصرف (مباع أو مستخدم)
    Damaged,    // تالف
    Reserved    // محجوز لطلبيات معلقة
}
