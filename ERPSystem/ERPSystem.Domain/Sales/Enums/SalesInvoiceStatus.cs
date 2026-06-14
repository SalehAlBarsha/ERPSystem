namespace ERPSystem.Domain.Sales.Enums;

public enum SalesInvoiceStatus
{
    Draft,              // مسودة
    Approved,           // معتمدة (مرحلة ومؤثرة مخزنياً ومالياً)
    Cancelled,          // ملغاة
    Modified            // معدلة (تم إلغاؤها بقيد عكسي وإنشاء بديل)
}
