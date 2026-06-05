namespace ERPSystem.Domain.POS.Enums;

public enum PosSessionStatus
{
    Open,           // مفتوحة
    SoftClosed,     // مغلقة محلياً من الكاشير (بانتظار المراجعة)
    HardClosed      // مغلقة نهائياً ومرحلة محاسبياً
}
