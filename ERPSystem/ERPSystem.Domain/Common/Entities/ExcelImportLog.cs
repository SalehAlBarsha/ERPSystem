namespace ERPSystem.Domain.Common.Entities;

/// <summary>
/// سجل عمليات استيراد ملفات الإكسل — يُحفظ تلقائياً بعد كل عملية استيراد
/// </summary>
public class ExcelImportLog
{
    public int Id { get; set; }

    /// <summary>
    /// اسم الوحدة: "Items", "Accounts", "Employees", "ItemCategories", "PriceListComponents"
    /// </summary>
    public string ModuleName { get; set; } = string.Empty;

    /// <summary>
    /// اسم الملف الأصلي
    /// </summary>
    public string FileName { get; set; } = string.Empty;

    /// <summary>
    /// إجمالي عدد الصفوف في الملف
    /// </summary>
    public int TotalRows { get; set; }

    /// <summary>
    /// عدد العناصر المضافة (جديدة)
    /// </summary>
    public int ImportedCount { get; set; }

    /// <summary>
    /// عدد العناصر المحدّثة
    /// </summary>
    public int UpdatedCount { get; set; }

    /// <summary>
    /// عدد العناصر التي فشل استيرادها
    /// </summary>
    public int FailedCount { get; set; }

    /// <summary>
    /// ملخص الأخطاء بصيغة JSON (أول 50 خطأ)
    /// </summary>
    public string? ErrorsSummary { get; set; }

    /// <summary>
    /// اسم المستخدم الذي نفذ العملية
    /// </summary>
    public string ImportedBy { get; set; } = string.Empty;

    /// <summary>
    /// تاريخ ووقت العملية
    /// </summary>
    public DateTime ImportedAt { get; set; }

    /// <summary>
    /// مدة العملية بالثواني
    /// </summary>
    public double DurationSeconds { get; set; }

    /// <summary>
    /// هل نجحت العملية بشكل عام
    /// </summary>
    public bool Success { get; set; }
}
