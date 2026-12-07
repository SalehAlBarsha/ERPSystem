using ERPSystem.Domain.Common;
using ERPSystem.Domain.Inventory.Entities;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.POS.Enums;
using ERPSystem.Domain.System.Entities;

namespace ERPSystem.Domain.POS.Entities;

public class PosConfig : AuditableEntity
{
    public string Code { get; set; } = string.Empty;                // "POS-001"
    public string NameAr { get; set; } = string.Empty;
    public string? NameEn { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsMaster { get; set; }              // نقطة البيع الماستر

    // الفرع المرتبط
    public int? BranchId { get; set; }
    public Branch? Branch { get; set; }

    // المستودع والموقع
    public int DefaultWarehouseId { get; set; }     // المستودع الافتراضي
    public Warehouse DefaultWarehouse { get; set; } = null!;
    public bool AllowMultipleWarehouses { get; set; } // السماح باختيار مستودعات أخرى

    // الإعدادات المالية
    public int DefaultPriceListId { get; set; }
    public PriceList DefaultPriceList { get; set; } = null!;
    public int CashPaymentMethodId { get; set; }       // طريقة الدفع النقدي الافتراضية
    public PaymentMethod CashPaymentMethod { get; set; } = null!;

    // الحسابات المحاسبية (اصبحت nullable لانها تورث من الفرع اختياريا)
    public int? RevenueAccountId { get; set; }          // حساب إيرادات المبيعات
    public Account? RevenueAccount { get; set; }
    public int? CostOfGoodsAccountId { get; set; }      // حساب تكلفة البضاعة المباعة
    public Account? CostOfGoodsAccount { get; set; }
    public int? InventoryAccountId { get; set; }         // حساب المخزون
    public Account? InventoryAccount { get; set; }
    public int? TaxAccountId { get; set; }              // حساب الضريبة
    public Account? TaxAccount { get; set; }
    public int? DiscountAccountId { get; set; }         // حساب الخصومات
    public Account? DiscountAccount { get; set; }
    public int? CustomerReceivableAccountId { get; set; } // حساب ذمم العملاء (للآجل)
    public Account? CustomerReceivableAccount { get; set; }

    // الحسابات المحاسبية الإضافية والعميل الافتراضي
    public int? DefaultCustomerId { get; set; }
    public Customer? DefaultCustomer { get; set; }
    public int? SafeId { get; set; }
    public Safe? Safe { get; set; }
    public int? CostCenterId { get; set; }
    public CostCenter? CostCenter { get; set; }

    // إعدادات التشغيل
    public bool EnableTax { get; set; } = true;         // تفعيل / إلغاء الضريبة على نقطة البيع
    public decimal TaxRate { get; set; }                // نسبة الضريبة % (حالياً 0)
    public bool TaxInclusive { get; set; }              // الأسعار شاملة الضريبة
    public int RefundDaysLimit { get; set; } = 30;      // مدة صلاحية المرتجع بالأيام
    public decimal CashDropThreshold { get; set; }      // حد التنبيه لسحب النقدية
    public bool AllowNegativeInventory { get; set; }    // السماح بالمخزون السالب (للأوفلاين)
    public bool AllowCreditSale { get; set; }           // السماح بالبيع الآجل
    public bool RequireCustomerForCredit { get; set; } = true; // إلزام اختيار عميل للآجل

    // طباعة
    public string? ReceiptHeader { get; set; }          // رأس الإيصال
    public string? ReceiptFooter { get; set; }          // ذيل الإيصال
    public string? PrinterName { get; set; }            // اسم الطابعة
    public PrinterType PrinterType { get; set; }        // نوع الطابعة
    public int PrinterWidth { get; set; } = 80;         // عرض الطباعة (58mm أو 80mm)

    public ICollection<PosConfigPaymentMethod> PaymentMethods { get; set; } = new List<PosConfigPaymentMethod>();
    public ICollection<PosConfigWarehouse> Warehouses { get; set; } = new List<PosConfigWarehouse>();  // المستودعات المسموحة
    public ICollection<PosSession> Sessions { get; set; } = new List<PosSession>();
}
