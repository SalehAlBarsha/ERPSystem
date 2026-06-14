namespace ERPSystem.Domain.Sales.Enums;

public enum QuoteStatus
{
    Draft,              // مسودة
    Sent,               // مرسلة للعميل
    Accepted,           // مقبولة
    Rejected,           // مرفوضة
    Expired,            // منتهية الصلاحية
    ConvertedToInvoice  // محولة لفاتورة مبيعات
}
