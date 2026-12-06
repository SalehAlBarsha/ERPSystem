using ClosedXML.Excel;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Inventory.Entities;
using ERPSystem.Domain.Inventory.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.Inventory.PhysicalCounts.Commands;

// =================== Export Physical Count Excel ===================
public class ExportPhysicalCountExcelQuery : IRequest<byte[]>
{
    public int Id { get; set; }
}

public class ExportPhysicalCountExcelQueryHandler : IRequestHandler<ExportPhysicalCountExcelQuery, byte[]>
{
    private readonly IERPDbContext _context;

    public ExportPhysicalCountExcelQueryHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<byte[]> Handle(ExportPhysicalCountExcelQuery request, CancellationToken cancellationToken)
    {
        var count = await _context.PhysicalCounts
            .Include(c => c.Warehouse)
            .Include(c => c.Lines).ThenInclude(l => l.Item).ThenInclude(i => i.PrimaryUOM)
            .Include(c => c.Lines).ThenInclude(l => l.ItemBatch)
            .FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken);

        if (count == null)
            throw new Exception("جلسة الجرد غير موجودة.");

        using var workbook = new XLWorkbook();
        var ws = workbook.Worksheets.Add("كشف الجرد الفعلي");
        ws.RightToLeft = true;

        // Title & Info
        ws.Cell(1, 1).Value = $"كشف الجرد الفعلي - رقم الجلسة: {count.CountNumber}";
        ws.Cell(1, 1).Style.Font.Bold = true;
        ws.Cell(1, 1).Style.Font.FontSize = 14;
        ws.Range(1, 1, 1, 10).Merge().Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

        ws.Cell(2, 1).Value = $"المستودع: {count.Warehouse?.NameAr} | التاريخ: {count.CountDate:yyyy-MM-dd} | الحالة: {count.Status}";
        ws.Range(2, 1, 2, 10).Merge().Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

        // Table Headers
        int headerRow = 4;
        string[] headers = new[]
        {
            "كود الصنف",
            "اسم الصنف",
            "الوحدة",
            "الدفعة",
            "الرصيد بالنظام",
            "سعر التكلفة الحالي",
            "الكمية المجرودة (الفعلي)",
            "نوع التسوية",
            "قيمة التسوية",
            "الملاحظات"
        };

        for (int i = 0; i < headers.Length; i++)
        {
            var cell = ws.Cell(headerRow, i + 1);
            cell.Value = headers[i];
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#1B5E20"); // Dark Forest Green
            cell.Style.Font.FontColor = XLColor.White;
            cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        }

        int row = 5;
        foreach (var line in count.Lines)
        {
            var diffQty = line.DifferenceQuantity;
            var diffType = diffQty < 0 ? "عجز" : (diffQty > 0 ? "زيادة" : "مطابق");

            ws.Cell(row, 1).Value = line.Item?.ItemCode ?? "";
            ws.Cell(row, 2).Value = line.Item?.NameAr ?? "";
            ws.Cell(row, 3).Value = line.Item?.PrimaryUOM?.NameAr ?? "";
            ws.Cell(row, 4).Value = line.ItemBatch?.BatchNumber ?? "-";
            ws.Cell(row, 5).Value = (double)line.SystemQuantity;
            ws.Cell(row, 6).Value = (double)line.UnitCost;
            ws.Cell(row, 7).Value = (double)line.CountedQuantity;
            ws.Cell(row, 8).Value = diffType;
            ws.Cell(row, 9).Value = (double)line.DifferenceValue;
            ws.Cell(row, 10).Value = line.Notes ?? "";

            // Highlight differences
            if (diffQty < 0)
            {
                ws.Cell(row, 8).Style.Font.FontColor = XLColor.Red;
                ws.Cell(row, 8).Style.Font.Bold = true;
                ws.Cell(row, 9).Style.Font.FontColor = XLColor.Red;
            }
            else if (diffQty > 0)
            {
                ws.Cell(row, 8).Style.Font.FontColor = XLColor.Green;
                ws.Cell(row, 8).Style.Font.Bold = true;
                ws.Cell(row, 9).Style.Font.FontColor = XLColor.Green;
            }

            // Editable highlight on CountedQuantity and UnitCost
            ws.Cell(row, 6).Style.Fill.BackgroundColor = XLColor.FromHtml("#E8F5E9");
            ws.Cell(row, 7).Style.Fill.BackgroundColor = XLColor.FromHtml("#FFF9C4"); // Light yellow for data entry

            row++;
        }

        ws.Columns().AdjustToContents();

        using var ms = new MemoryStream();
        workbook.SaveAs(ms);
        return ms.ToArray();
    }
}

// =================== Import Physical Count Excel ===================
public class ImportPhysicalCountExcelCommand : IRequest<ImportPhysicalCountExcelResult>
{
    public int Id { get; set; }
    public byte[] FileContent { get; set; } = Array.Empty<byte>();
}

public class ImportPhysicalCountExcelResult
{
    public bool Success { get; set; }
    public int UpdatedLinesCount { get; set; }
    public string Message { get; set; } = string.Empty;
}

public class ImportPhysicalCountExcelCommandHandler : IRequestHandler<ImportPhysicalCountExcelCommand, ImportPhysicalCountExcelResult>
{
    private readonly IERPDbContext _context;

    public ImportPhysicalCountExcelCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<ImportPhysicalCountExcelResult> Handle(ImportPhysicalCountExcelCommand request, CancellationToken cancellationToken)
    {
        var count = await _context.PhysicalCounts
            .Include(c => c.Lines).ThenInclude(l => l.Item)
            .Include(c => c.Lines).ThenInclude(l => l.ItemBatch)
            .FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken);

        if (count == null)
            throw new Exception("جلسة الجرد غير موجودة.");

        if (count.Status == PhysicalCountStatus.Approved || count.Status == PhysicalCountStatus.Cancelled)
            throw new Exception("لا يمكن استيراد أو تعديل جلسة جرد معتمدة أو ملغاة.");

        if (request.FileContent == null || request.FileContent.Length == 0)
            throw new Exception("ملف الإكسيل فارغ.");

        using var ms = new MemoryStream(request.FileContent);
        using var workbook = new XLWorkbook(ms);
        var ws = workbook.Worksheets.FirstOrDefault();
        if (ws == null)
            throw new Exception("لا توجد أوراق عمل في الملف.");

        var range = ws.RangeUsed();
        if (range == null)
            throw new Exception("ملف الإكسيل فارغ.");

        // Find header row by searching for "كود الصنف" or "رمز" or "code"
        IXLRangeRow? headerRow = null;
        int codeCol = 1;
        int batchCol = -1;
        int countedQtyCol = -1;
        int costCol = -1;
        int notesCol = -1;

        foreach (var r in range.Rows())
        {
            for (int c = 1; c <= r.CellCount(); c++)
            {
                var val = r.Cell(c).GetString().Trim().ToLower();
                if (val.Contains("كود") || val.Contains("رمز") || val.Contains("code"))
                {
                    headerRow = r;
                    break;
                }
            }
            if (headerRow != null) break;
        }

        if (headerRow != null)
        {
            for (int c = 1; c <= headerRow.CellCount(); c++)
            {
                var h = headerRow.Cell(c).GetString().Trim().ToLower();
                if (h.Contains("كود") || h.Contains("رمز") || h.Contains("code")) codeCol = c;
                else if (h.Contains("دفعة") || h.Contains("batch")) batchCol = c;
                else if (h.Contains("مجرود") || h.Contains("فعلي") || h.Contains("counted") || h.Contains("actual")) countedQtyCol = c;
                else if (h.Contains("تكلف") || h.Contains("سعر") || h.Contains("cost") || h.Contains("price")) costCol = c;
                else if (h.Contains("ملاحظ") || h.Contains("note")) notesCol = c;
            }
        }

        // Fallbacks if not detected by name
        if (batchCol == -1) batchCol = 4;
        if (countedQtyCol == -1) countedQtyCol = 7;
        if (costCol == -1) costCol = 6;
        if (notesCol == -1) notesCol = 10;

        int startRowIndex = headerRow != null ? headerRow.RowNumber() + 1 : 2;
        var dataRows = ws.Rows(startRowIndex, range.LastRow().RowNumber());

        int updatedCount = 0;
        var linesLookup = count.Lines
            .Where(l => l.Item != null && !string.IsNullOrEmpty(l.Item.ItemCode))
            .ToLookup(l => l.Item.ItemCode.Trim().ToLower());

        foreach (var r in dataRows)
        {
            var code = r.Cell(codeCol).GetString().Trim();
            if (string.IsNullOrEmpty(code)) continue;

            var matchingLines = linesLookup[code.ToLower()].ToList();
            if (!matchingLines.Any()) continue;

            var batchVal = batchCol > 0 ? r.Cell(batchCol).GetString().Trim() : "";
            if (!string.IsNullOrEmpty(batchVal) && batchVal != "-")
            {
                var batchFiltered = matchingLines
                    .Where(l => l.ItemBatch != null && l.ItemBatch.BatchNumber.Equals(batchVal, StringComparison.OrdinalIgnoreCase))
                    .ToList();
                if (batchFiltered.Any())
                    matchingLines = batchFiltered;
            }

            var countedQtyStr = r.Cell(countedQtyCol).GetString().Trim();
            if (decimal.TryParse(countedQtyStr, out var countedQty) && countedQty >= 0)
            {
                // Also check if UnitCost was supplied and can be edited
                decimal? unitCost = null;
                if (costCol > 0)
                {
                    var costStr = r.Cell(costCol).GetString().Trim();
                    if (decimal.TryParse(costStr, out var parsedCost) && parsedCost >= 0)
                    {
                        unitCost = parsedCost;
                    }
                }

                var notes = notesCol > 0 ? r.Cell(notesCol).GetString().Trim() : null;

                foreach (var line in matchingLines)
                {
                    line.CountedQuantity = countedQty;
                    if (unitCost.HasValue)
                    {
                        line.UnitCost = unitCost.Value;
                    }
                    if (!string.IsNullOrEmpty(notes))
                    {
                        line.Notes = notes;
                    }
                    updatedCount++;
                }
            }
        }

        if (updatedCount > 0)
        {
            count.Status = PhysicalCountStatus.InProgress;
            count.UpdatedAt = DateTime.Now;
            count.UpdatedBy = "ExcelImport";
            await _context.SaveChangesAsync(cancellationToken);
        }

        return new ImportPhysicalCountExcelResult
        {
            Success = updatedCount > 0,
            UpdatedLinesCount = updatedCount,
            Message = updatedCount > 0 
                ? $"تم تحديث {updatedCount} بنداً من ملف الإكسيل بنجاح."
                : "لم يتم العثور على بنود مطابقة لتحديثها من الملف."
        };
    }
}
