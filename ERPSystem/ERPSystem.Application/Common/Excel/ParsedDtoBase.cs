namespace ERPSystem.Application.Common.Excel;

/// <summary>
/// الكلاس الأساسي لكل DTOs المستخدمة في تحليل ملفات الإكسل.
/// يحتوي على الخصائص المشتركة بين كل الوحدات (أصناف، حسابات، موظفين...).
/// </summary>
public abstract class ParsedDtoBase
{
    /// <summary>
    /// هل البيانات صالحة للاستيراد
    /// </summary>
    public bool IsValid { get; set; } = true;

    /// <summary>
    /// قائمة أخطاء التحقق
    /// </summary>
    public List<string> ValidationErrors { get; set; } = new();

    /// <summary>
    /// هل هذا السطر تحديث لبيانات موجودة (true) أم إضافة جديدة (false)
    /// </summary>
    public bool IsUpdate { get; set; }

    /// <summary>
    /// رقم السطر في ملف الإكسل (مفيد لرسائل الخطأ)
    /// </summary>
    public int RowNumber { get; set; }

    /// <summary>
    /// إضافة خطأ وتعيين IsValid = false
    /// </summary>
    public void AddError(string error)
    {
        ValidationErrors.Add(error);
        IsValid = false;
    }

    /// <summary>
    /// إضافة تنبيه بدون تغيير حالة الصلاحية
    /// </summary>
    public void AddWarning(string warning)
    {
        ValidationErrors.Add($"تنبيه: {warning}");
    }
}
