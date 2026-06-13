using ERPSystem.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Diagnostics;
using System.Text.Json;

namespace ERPSystem.Application.Common.Excel;

/// <summary>
/// كلاس أب لاستيراد البيانات من ملفات الإكسل — يحتوي على المنطق المشترك:
/// - Batch Save (كل 500 كيان)
/// - ChangeTracker.Clear لتقليل الذاكرة
/// - Database Transaction
/// - Progress callback
/// - Audit Log تلقائي
/// </summary>
/// <typeparam name="TDto">نوع الـ DTO الخاص بالوحدة</typeparam>
public abstract class ExcelImportServiceBase<TDto> where TDto : ParsedDtoBase
{
    protected readonly IERPDbContext _context;
    protected readonly ILogger _logger;

    /// <summary>
    /// حجم الدفعة — عدد الكيانات التي تُحفظ في SaveChanges واحد
    /// </summary>
    protected virtual int BatchSize => 500;

    /// <summary>
    /// كل كم عنصر يتم إرسال إشعار التقدم (لتجنب إرسال كثير جداً)
    /// </summary>
    protected virtual int ProgressInterval => 100;

    /// <summary>
    /// اسم الوحدة (للاستخدام في Audit Log)
    /// مثال: "Items", "Accounts", "Employees"
    /// </summary>
    protected abstract string ModuleName { get; }

    protected ExcelImportServiceBase(IERPDbContext context, ILogger logger)
    {
        _context = context;
        _logger = logger;
    }

    /// <summary>
    /// إعداد ما قبل الاستيراد: تحميل البيانات المرجعية، إنشاء مراجع مفقودة...
    /// يُستدعى مرة واحدة قبل بدء الحلقة الرئيسية.
    /// </summary>
    protected abstract Task PreImportSetupAsync(List<TDto> validItems, CancellationToken cancellationToken);

    /// <summary>
    /// معالجة عنصر واحد: إنشاء أو تحديث الكيان في قاعدة البيانات.
    /// يُرجع true إذا كان تحديث، false إذا كان إضافة جديدة، null إذا تم تخطيه.
    /// </summary>
    protected abstract Task<bool?> ProcessItemAsync(TDto dto, CancellationToken cancellationToken);

    /// <summary>
    /// استخراج معرّف فريد من الـ DTO (للعرض في شريط التقدم)
    /// مثال: ItemCode, AccountCode, EmployeeNumber
    /// </summary>
    protected abstract string GetItemDisplayKey(TDto dto);

    /// <summary>
    /// تنفيذ عملية الاستيراد الكاملة مع Batch Save + Transaction + Progress
    /// </summary>
    /// <param name="items">كل العناصر (سيتم فلترة الصالحة فقط)</param>
    /// <param name="fileName">اسم الملف (لسجل Audit)</param>
    /// <param name="importedBy">اسم المستخدم</param>
    /// <param name="onProgress">callback للتقدم: (processed, total, currentItem)</param>
    /// <param name="cancellationToken"></param>
    public async Task<ExcelImportResult> ImportAsync(
        List<TDto> items,
        string fileName,
        string importedBy,
        Func<int, int, string, Task>? onProgress = null,
        CancellationToken cancellationToken = default)
    {
        var sw = Stopwatch.StartNew();
        var result = new ExcelImportResult
        {
            Success = true,
            TotalRows = items.Count
        };

        var validItems = items.Where(i => i.IsValid).ToList();

        if (!validItems.Any())
        {
            result.Success = false;
            result.Errors.Add("لا توجد عناصر صالحة للاستيراد.");
            return result;
        }

        _logger.LogInformation(
            "[{Module}] بدء استيراد {ValidCount} من {TotalCount} عنصر. الملف: {FileName}",
            ModuleName, validItems.Count, items.Count, fileName);

        // بدء Transaction
        using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            // إعداد ما قبل الاستيراد
            await PreImportSetupAsync(validItems, cancellationToken);

            int batchCounter = 0;
            int totalProcessed = 0;

            foreach (var dto in validItems)
            {
                try
                {
                    var wasUpdate = await ProcessItemAsync(dto, cancellationToken);

                    if (wasUpdate == true)
                        result.UpdatedCount++;
                    else if (wasUpdate == false)
                        result.ImportedCount++;
                    else
                        result.SkippedCount++;

                    batchCounter++;
                    totalProcessed++;

                    // حفظ كل BatchSize كيان
                    if (batchCounter >= BatchSize)
                    {
                        await _context.SaveChangesAsync(cancellationToken);
                        _context.ChangeTracker.Clear(); // تنظيف الذاكرة
                        batchCounter = 0;
                    }

                    // إرسال التقدم
                    if (totalProcessed % ProgressInterval == 0 && onProgress != null)
                    {
                        await onProgress(totalProcessed, validItems.Count, GetItemDisplayKey(dto));
                    }
                }
                catch (Exception ex)
                {
                    var key = GetItemDisplayKey(dto);
                    result.Errors.Add($"خطأ عند معالجة '{key}': {ex.Message}");
                    result.SkippedCount++;
                    _logger.LogWarning(ex, "[{Module}] خطأ عند معالجة العنصر: {Key}", ModuleName, key);
                }
            }

            // حفظ المتبقي
            if (batchCounter > 0)
            {
                await _context.SaveChangesAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);

            // إرسال التقدم النهائي
            if (onProgress != null)
            {
                await onProgress(validItems.Count, validItems.Count, "اكتمل");
            }

            _logger.LogInformation(
                "[{Module}] اكتمل الاستيراد. إضافة: {Added}, تحديث: {Updated}, تخطي: {Skipped}, أخطاء: {Errors}",
                ModuleName, result.ImportedCount, result.UpdatedCount, result.SkippedCount, result.Errors.Count);
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync(cancellationToken);
            result.Success = false;
            result.Errors.Add($"حدث خطأ أثناء الحفظ: {ex.Message}");
            _logger.LogError(ex, "[{Module}] فشل الاستيراد — تم التراجع (Rollback)", ModuleName);
        }

        sw.Stop();
        result.Duration = sw.Elapsed;

        // حفظ سجل عملية الاستيراد (Audit Log)
        try
        {
            await SaveAuditLogAsync(result, fileName, importedBy, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "[{Module}] فشل حفظ سجل الاستيراد (Audit Log)", ModuleName);
        }

        return result;
    }

    /// <summary>
    /// حفظ سجل عملية الاستيراد في جدول ExcelImportLogs
    /// </summary>
    private async Task SaveAuditLogAsync(ExcelImportResult result, string fileName, string importedBy, CancellationToken cancellationToken)
    {
        var log = new Domain.Common.Entities.ExcelImportLog
        {
            ModuleName = ModuleName,
            FileName = fileName,
            TotalRows = result.TotalRows,
            ImportedCount = result.ImportedCount,
            UpdatedCount = result.UpdatedCount,
            FailedCount = result.SkippedCount,
            ErrorsSummary = result.Errors.Any() ? JsonSerializer.Serialize(result.Errors.Take(50)) : null,
            ImportedBy = importedBy,
            ImportedAt = DateTime.UtcNow,
            DurationSeconds = result.Duration.TotalSeconds,
            Success = result.Success
        };

        _context.ExcelImportLogs.Add(log);
        await _context.SaveChangesAsync(cancellationToken);
    }
}
