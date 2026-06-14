using ERPSystem.Domain.Common;
using ERPSystem.Domain.Inventory.Entities;
using ERPSystem.Domain.Sales.Enums;

namespace ERPSystem.Domain.Sales.Entities;

public class SalesInvoiceLine : BaseEntity
{
    public int SalesInvoiceId { get; set; }
    public SalesInvoice SalesInvoice { get; set; } = null!;
    
    public InvoiceLineType LineType { get; set; } = InvoiceLineType.Item;
    
    // صنف مخزني (اختياري في حال الأسطر النصية الحرة)
    public int? ItemId { get; set; }
    public Item? Item { get; set; }
    
    // سيريال نمبر في حال السلع المتتبعة بالسيريال
    public int? ItemSerialId { get; set; }
    public ItemSerial? ItemSerial { get; set; }

    // وصف نصي حر (للخدمات والاستشارات والبنود الحرة)
    public string? FreeTextDescription { get; set; }

    // المراجع لعروض الأسعار
    public int? SourceQuoteLineId { get; set; }
    public decimal? OriginalQuotePrice { get; set; }      // السعر الأصلي في عرض السعر للمقارنة

    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal DiscountPercentage { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TaxPercentage { get; set; } = 15;
    public decimal TaxAmount { get; set; }
    public decimal LineTotal { get; set; }
    
    // التكلفة وهامش الربح
    public decimal CostPrice { get; set; }              // تكلفة الصنف لحظة البيع (لتقارير الأرباح)
    public decimal ProfitAmount => LineTotal - (CostPrice * Quantity);
    
    public int LineOrder { get; set; }
}
