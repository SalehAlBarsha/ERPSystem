using ClosedXML.Excel;
using Microsoft.Extensions.Logging;

namespace ERPSystem.Application.Common.Excel;

/// <summary>
/// كلاس أب لتحليل ملفات الإكسل — يحتوي على كل المنطق المشترك بين الوحدات.
/// كل وحدة (أصناف، حسابات، موظفين...) ترث منه وتُنفذ الدوال المجردة فقط.
/// </summary>
/// <typeparam name="TDto">نوع الـ DTO الخاص بالوحدة (يجب أن يرث ParsedDtoBase)</typeparam>
public abstract class ExcelParserBase<TDto> where TDto : ParsedDtoBase, new()
{
    protected readonly ILogger _logger;

    protected ExcelParserBase(ILogger logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// تحميل البيانات المرجعية من قاعدة البيانات (وحدات قياس، تصنيفات، أكواد موجودة...).
    /// يُستدعى مرة واحدة قبل بدء التحليل.
    /// </summary>
    protected abstract Task LoadLookupsAsync(CancellationToken cancellationToken);

    /// <summary>
    /// قراءة سطر واحد من ملف الإكسل وتحويله إلى DTO.
    /// لا تضع منطق التحقق هنا — ضعه في ValidateRow.
    /// </summary>
    protected abstract TDto ParseRow(IXLRow row, int rowNumber);

    /// <summary>
    /// التحقق من صحة بيانات سطر واحد (حقول مطلوبة، تكرارات، مراجع...).
    /// استخدم dto.AddError() و dto.AddWarning() لإضافة الأخطاء والتنبيهات.
    /// </summary>
    /// <param name="dto">البيانات المحللة</param>
    /// <param name="seenKeys">مجموعة المفاتيح التي ظهرت في الملف حتى الآن (لكشف التكرار)</param>
    protected abstract void ValidateRow(TDto dto, HashSet<string> seenKeys);

    /// <summary>
    /// استخراج المفتاح الفريد من الـ DTO (مثل ItemCode, AccountCode...).
    /// يُستخدم لكشف التكرار داخل الملف.
    /// </summary>
    protected abstract string? GetRowKey(TDto dto);

    /// <summary>
    /// تحليل ملف إكسل كامل وإرجاع النتائج مع أخطاء التحقق.
    /// هذه هي الدالة الرئيسية التي تُستدعى من الـ MediatR Handler.
    /// </summary>
    public async Task<ExcelParseResult<TDto>> ParseAsync(byte[] fileContent, string fileName, CancellationToken cancellationToken)
    {
        var result = new ExcelParseResult<TDto>();

        if (fileContent == null || fileContent.Length == 0)
        {
            result.GlobalError = "الملف فارغ.";
            return result;
        }

        try
        {
            using var stream = new MemoryStream(fileContent);
            using var workbook = new XLWorkbook(stream);
            var worksheet = workbook.Worksheets.FirstOrDefault();

            if (worksheet == null)
            {
                result.GlobalError = "الملف لا يحتوي على أوراق عمل.";
                return result;
            }

            var rangeUsed = worksheet.RangeUsed();
            if (rangeUsed == null)
            {
                result.GlobalError = "الملف لا يحتوي على بيانات.";
                return result;
            }

            var rows = rangeUsed.RowsUsed().Skip(1); // تخطي صف العناوين
            if (!rows.Any())
            {
                result.GlobalError = "الملف لا يحتوي على بيانات (صف العناوين فقط).";
                return result;
            }

            _logger.LogInformation("بدء تحليل ملف الإكسل: {FileName}, عدد الصفوف: {RowCount}", fileName, rows.Count());

            // تحميل البيانات المرجعية مرة واحدة
            await LoadLookupsAsync(cancellationToken);

            var seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var row in rows)
            {
                var dto = new TDto();
                try
                {
                    var xlRow = worksheet.Row(row.RowNumber());
                    dto = ParseRow(xlRow, row.RowNumber());
                    dto.RowNumber = row.RowNumber();

                    // فحص التكرار داخل الملف
                    var key = GetRowKey(dto);
                    if (!string.IsNullOrEmpty(key))
                    {
                        var normalizedKey = key.Trim().ToLower();
                        if (seenKeys.Contains(normalizedKey))
                        {
                            dto.AddError($"القيمة '{key}' مكررة داخل ملف الإكسل.");
                        }
                        seenKeys.Add(normalizedKey);
                    }

                    ValidateRow(dto, seenKeys);
                }
                catch (Exception ex)
                {
                    dto.AddError($"خطأ في السطر {row.RowNumber()}: {ex.Message}");
                    _logger.LogWarning(ex, "Error parsing row {RowNumber} in file {FileName}", row.RowNumber(), fileName);
                }

                result.Items.Add(dto);
            }

            _logger.LogInformation(
                "اكتمل تحليل الملف: {FileName}. إجمالي: {Total}, صالح: {Valid}, أخطاء: {Invalid}, تحديث: {Update}",
                fileName, result.TotalRows, result.ValidCount, result.InvalidCount, result.UpdateCount);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "فشل في قراءة ملف الإكسل: {FileName}", fileName);
            result.GlobalError = "فشل في قراءة ملف الإكسل. تأكد من أن الملف بصيغة .xlsx صالحة وغير محمي بكلمة مرور.";
        }

        return result;
    }
}
