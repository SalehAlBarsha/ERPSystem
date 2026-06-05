namespace ERPSystem.Domain.POS.Enums;

public enum PosCashMovementType
{
    CashIn,         // إدخال نقدية للعهدة
    CashOut,        // إخراج نقدية (مصروفات)
    CashDrop,       // توريد نقدية للمشرف/الخزنة المركزية
    PettyCash       // نثريات
}
