namespace ERPSystem.Application.Common.Excel;

/// <summary>
/// نتيجة تحليل ملف إكسل — تُستخدم لنقل البيانات المحللة إلى الواجهة للمعاينة
/// </summary>
public class ExcelParseResult<TDto> where TDto : ParsedDtoBase
{
    /// <summary>
    /// قائمة العناصر المحللة
    /// </summary>
    public List<TDto> Items { get; set; } = new();

    /// <summary>
    /// إجمالي عدد الصفوف
    /// </summary>
    public int TotalRows => Items.Count;

    /// <summary>
    /// عدد الصفوف الصالحة
    /// </summary>
    public int ValidCount => Items.Count(i => i.IsValid);

    /// <summary>
    /// عدد الصفوف التي تحتوي أخطاء
    /// </summary>
    public int InvalidCount => Items.Count(i => !i.IsValid);

    /// <summary>
    /// عدد الصفوف التي ستُحدّث بيانات موجودة
    /// </summary>
    public int UpdateCount => Items.Count(i => i.IsUpdate);

    /// <summary>
    /// خطأ على مستوى الملف (ملف تالف، فارغ، صيغة خاطئة...)
    /// null إذا تم تحليل الملف بنجاح
    /// </summary>
    public string? GlobalError { get; set; }

    /// <summary>
    /// هل التحليل نجح (لا يوجد خطأ على مستوى الملف)
    /// </summary>
    public bool IsSuccess => string.IsNullOrEmpty(GlobalError);
}
