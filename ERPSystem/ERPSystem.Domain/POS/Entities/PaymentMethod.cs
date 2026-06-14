using ERPSystem.Domain.Common;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;

namespace ERPSystem.Domain.POS.Entities;

public class PaymentMethod : AuditableEntity
{
    public string Code { get; set; } = string.Empty;            // "CASH", "VISA", "MADA"
    public string NameAr { get; set; } = string.Empty;
    public string? NameEn { get; set; }
    public PaymentMethodType Type { get; set; } // Cash, BankCard, BankTransfer, Credit, Other
    public bool IsActive { get; set; } = true;

    // ربط محاسبي
    public int? AccountId { get; set; }         // الحساب المحاسبي المرتبط
    public Account? Account { get; set; }
    public int? BankId { get; set; }            // للبطاقات البنكية
    public Bank? Bank { get; set; }
    public int? SafeId { get; set; }            // للنقدي
    public Safe? Safe { get; set; }

    public bool RequiresReference { get; set; }  // يتطلب رقم مرجعي (رقم العملية)
    public bool AllowRefund { get; set; } = true;

    // إعدادات عمولات البطاقات البنكية والحسابات الوسيطة
    public decimal AdjustmentRate { get; set; }           // نسبة عمولة البنك (مثال: 1.5%)
    public int? IntermediaryAccountId { get; set; }       // حساب وسيط للتحصيل البنكي
    public Account? IntermediaryAccount { get; set; }
    public bool UseIntermediaryAccount { get; set; }      // تشغيل خيار الحساب الوسيط
}

