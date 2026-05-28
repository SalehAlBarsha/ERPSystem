namespace ERPSystem.Domain.Inventory.Enums;

public enum ItemType
{
    RawMaterial,      // مواد خام
    FinishedProduct,  // منتجات تامة
    SparePart,        // قطع غيار
    OfficeSupply,     // مستلزمات مكتبية
    Service           // خدمات (لا يُتتبع مخزونياً)
}
