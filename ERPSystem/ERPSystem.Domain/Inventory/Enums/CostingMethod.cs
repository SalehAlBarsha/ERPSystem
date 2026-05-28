namespace ERPSystem.Domain.Inventory.Enums;

public enum CostingMethod
{
    WeightedAverage,        // المتوسط المرجح (WAC) - الافتراضي
    FIFO,                   // الوارد أولاً يصرف أولاً
    StandardCost,           // التكلفة المعيارية
    SpecificIdentification  // التحديد المحدد (بالرقم التسلسلي)
}
