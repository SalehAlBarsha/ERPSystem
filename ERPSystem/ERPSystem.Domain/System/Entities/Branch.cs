using ERPSystem.Domain.Common;
using ERPSystem.Domain.Accounting.Entities;
using System.Collections.Generic;

namespace ERPSystem.Domain.System.Entities;

public class Branch : AuditableEntity
{
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string? NameEn { get; set; }
    public bool IsActive { get; set; } = true;

    // مركز التكلفة التابع للفرع
    public int? CostCenterId { get; set; }
    public CostCenter? CostCenter { get; set; }

    // التوجيهات المحاسبية الافتراضية للفرع
    public int RevenueAccountId { get; set; }          // حساب إيرادات المبيعات
    public Account RevenueAccount { get; set; } = null!;

    public int CostOfGoodsAccountId { get; set; }      // حساب تكلفة البضاعة المباعة
    public Account CostOfGoodsAccount { get; set; } = null!;

    public int InventoryAccountId { get; set; }         // حساب المخزون
    public Account InventoryAccount { get; set; } = null!;

    public int? TaxAccountId { get; set; }              // حساب الضريبة
    public Account? TaxAccount { get; set; }

    public int? DiscountAccountId { get; set; }         // حساب الخصومات
    public Account? DiscountAccount { get; set; }

    public int? CustomerReceivableAccountId { get; set; } // حساب ذمم العملاء (للآجل)
    public Account? CustomerReceivableAccount { get; set; }
}
