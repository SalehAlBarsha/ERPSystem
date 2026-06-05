using ERPSystem.Domain.Common;
using ERPSystem.Domain.Inventory.Entities;

namespace ERPSystem.Domain.POS.Entities;

public class PosOrderLine : BaseEntity
{
    public int OrderId { get; set; }
    public PosOrder Order { get; set; } = null!;
    public int ItemId { get; set; }
    public Item Item { get; set; } = null!;

    public string ItemNameAr { get; set; } = string.Empty;              // نسخة ثابتة من اسم المنتج
    public string? ItemBarcode { get; set; }            // الباركود المستخدم

    public decimal Quantity { get; set; }
    public int UnitOfMeasureId { get; set; }
    public UnitOfMeasure UnitOfMeasure { get; set; } = null!;
    public decimal UnitPrice { get; set; }              // سعر الوحدة
    public decimal UnitCost { get; set; }               // تكلفة الوحدة (WAC)

    public decimal DiscountPercentage { get; set; }     // نسبة الخصم على البند
    public decimal DiscountAmount { get; set; }         // قيمة الخصم
    public decimal TaxAmount { get; set; }              // الضريبة
    public decimal LineTotal { get; set; }              // الإجمالي النهائي للبند

    public int LineOrder { get; set; }                  // ترتيب البند
    public string? Notes { get; set; }

    // مرجع المرتجع
    public int? OriginalLineId { get; set; }            // البند الأصلي (في حالة المرتجع)
    public PosOrderLine? OriginalLine { get; set; }
    public decimal? ReturnedQuantity { get; set; }      // الكمية المرتجعة من هذا البند
}
