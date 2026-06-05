namespace ERPSystem.Domain.POS.Enums;

public enum PosPaymentType
{
    Payment,            // دفعة مبيعات
    Refund,             // دفعة مرتجعات
    DebtCollection      // دفعة تحصيل ديون (غير مخصصة)
}
