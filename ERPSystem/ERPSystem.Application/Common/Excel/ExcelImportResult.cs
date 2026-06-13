namespace ERPSystem.Application.Common.Excel;

/// <summary>
/// نتيجة عملية الاستيراد الموحدة — تُستخدم عبر كل الوحدات
/// </summary>
public class ExcelImportResult
{
    /// <summary>
    /// هل نجحت العملية بشكل عام
    /// </summary>
    public bool Success { get; set; }

    /// <summary>
    /// إجمالي عدد الصفوف في الملف
    /// </summary>
    public int TotalRows { get; set; }

    /// <summary>
    /// عدد العناصر التي تم إضافتها (جديدة)
    /// </summary>
    public int ImportedCount { get; set; }

    /// <summary>
    /// عدد العناصر التي تم تحديثها (موجودة مسبقاً)
    /// </summary>
    public int UpdatedCount { get; set; }

    /// <summary>
    /// عدد العناصر التي تم تخطيها (أخطاء فردية)
    /// </summary>
    public int SkippedCount { get; set; }

    /// <summary>
    /// قائمة الأخطاء التفصيلية
    /// </summary>
    public List<string> Errors { get; set; } = new();

    /// <summary>
    /// مدة عملية الاستيراد
    /// </summary>
    public TimeSpan Duration { get; set; }
}
