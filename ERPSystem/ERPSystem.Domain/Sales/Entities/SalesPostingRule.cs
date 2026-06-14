using ERPSystem.Domain.Common;
using ERPSystem.Domain.System.Entities;
using ERPSystem.Domain.Inventory.Entities;
using ERPSystem.Domain.Accounting.Entities;

namespace ERPSystem.Domain.Sales.Entities;

public class SalesPostingRule : AuditableEntity
{
    public string Name { get; set; } = string.Empty;
    
    // شروط المطابقة (null تعني مطابقة الكل)
    public int? BranchId { get; set; }
    public Branch? Branch { get; set; }
    
    public int? ItemCategoryId { get; set; }
    public ItemCategory? ItemCategory { get; set; }
    
    public int? ItemId { get; set; }
    public Item? Item { get; set; }
    
    // الحسابات الموجهة
    public int RevenueAccountId { get; set; }           // حساب إيرادات المبيعات
    public Account RevenueAccount { get; set; } = null!;
    
    public int CostOfGoodsAccountId { get; set; }       // حساب تكلفة البضاعة المباعة
    public Account CostOfGoodsAccount { get; set; } = null!;
    
    public int InventoryAccountId { get; set; }          // حساب المخزون
    public Account InventoryAccount { get; set; } = null!;
    
    public int? DiscountAccountId { get; set; }          // حساب الخصومات
    public Account? DiscountAccount { get; set; }
    
    public int? TaxAccountId { get; set; }              // حساب ضريبة المخرجات
    public Account? TaxAccount { get; set; }
}
