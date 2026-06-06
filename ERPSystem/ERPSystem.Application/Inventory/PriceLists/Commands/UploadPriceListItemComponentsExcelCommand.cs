using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Inventory.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ClosedXML.Excel;

namespace ERPSystem.Application.Inventory.PriceLists.Commands;

public class UploadPriceListItemComponentsExcelCommand : IRequest<bool>
{
    public int PriceListId { get; set; }
    public byte[] ExcelData { get; set; } = Array.Empty<byte>();
}

public class UploadPriceListItemComponentsExcelCommandHandler : IRequestHandler<UploadPriceListItemComponentsExcelCommand, bool>
{
    private readonly IERPDbContext _context;

    public UploadPriceListItemComponentsExcelCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(UploadPriceListItemComponentsExcelCommand request, CancellationToken cancellationToken)
    {
        var priceList = await _context.PriceLists
            .FirstOrDefaultAsync(p => p.Id == request.PriceListId, cancellationToken)
            ?? throw new Exception("قائمة الأسعار غير موجودة.");

        using var stream = new MemoryStream(request.ExcelData);
        using var workbook = new XLWorkbook(stream);
        var worksheet = workbook.Worksheets.FirstOrDefault()
            ?? throw new Exception("ملف الاكسل فارغ ولا يحتوي على أوراق عمل.");

        var rows = worksheet.RowsUsed().Skip(1);
        var firstRow = worksheet.FirstRowUsed();
        int parentCodeCol = -1, componentCodeCol = -1, qtyCol = -1;

        for (int col = 1; col <= firstRow.LastCellUsed().Address.ColumnNumber; col++)
        {
            var header = firstRow.Cell(col).Value.ToString().Trim().ToLower();
            if (header == "parentitemcode" || header == "parentcode" || header == "كود الأب" || header == "كود الصنف الأب")
                parentCodeCol = col;
            else if (header == "componentitemcode" || header == "componentcode" || header == "كود المكون" || header == "كود الصنف المكون")
                componentCodeCol = col;
            else if (header == "quantity" || header == "qty" || header == "الكمية")
                qtyCol = col;
        }

        if (parentCodeCol == -1 || componentCodeCol == -1 || qtyCol == -1)
            throw new Exception("يجب أن يحتوي الملف على الأعمدة: كود الأب (ParentItemCode)، كود المكون (ComponentItemCode)، والكمية (Quantity).");

        // تحميل الأصناف للمطابقة
        var allItems = await _context.Items.AsNoTracking().ToListAsync(cancellationToken);
        var itemsByCode = allItems.ToDictionary(i => i.ItemCode.Trim().ToLower(), i => i.Id);

        // تجميع السطور المخزنة في الذاكرة لتجنب التكرار والتحقق من صحتها
        var parsedComponentsGrouped = new Dictionary<string, List<(int ComponentId, decimal Qty)>>();

        foreach (var row in rows)
        {
            var parentCode = row.Cell(parentCodeCol).Value.ToString().Trim().ToLower();
            var compCode = row.Cell(componentCodeCol).Value.ToString().Trim().ToLower();
            var qtyStr = row.Cell(qtyCol).Value.ToString().Trim();

            if (string.IsNullOrEmpty(parentCode) || string.IsNullOrEmpty(compCode)) continue;

            if (!itemsByCode.TryGetValue(parentCode, out var parentId))
                throw new Exception($"كود الصنف الأب '{parentCode}' غير موجود بالنظام في السطر {row.RowNumber()}.");

            if (!itemsByCode.TryGetValue(compCode, out var compId))
                throw new Exception($"كود صنف المكون '{compCode}' غير موجود بالنظام في السطر {row.RowNumber()}.");

            if (parentId == compId)
                throw new Exception($"لا يمكن إضافة الصنف '{parentCode}' كمكون لنفسه في السطر {row.RowNumber()}.");

            if (!decimal.TryParse(qtyStr, out var qty) || qty <= 0)
                throw new Exception($"كمية غير صالحة '{qtyStr}' في السطر {row.RowNumber()}، يجب أن تكون أكبر من الصفر.");

            if (!parsedComponentsGrouped.ContainsKey(parentCode))
                parsedComponentsGrouped[parentCode] = new List<(int, decimal)>();

            // منع التكرار لنفس المكون في نفس الأب
            if (parsedComponentsGrouped[parentCode].Any(c => c.ComponentId == compId))
                throw new Exception($"تكرر المكون '{compCode}' للصنف الأب '{parentCode}' في السطر {row.RowNumber()}.");

            parsedComponentsGrouped[parentCode].Add((compId, qty));
        }

        if (!parsedComponentsGrouped.Any())
            throw new Exception("لم يتم العثور على أي سطور بيانات صالحة في ملف الاكسل.");

        // معالجة كل أب على حدة
        foreach (var parentEntry in parsedComponentsGrouped)
        {
            var parentCode = parentEntry.Key;
            var parentId = itemsByCode[parentCode];

            // البحث عن بند قائمة الأسعار أو إنشائه إن لم يكن موجوداً
            var priceListItem = await _context.PriceListItems
                .Include(pi => pi.Components)
                .FirstOrDefaultAsync(pi => pi.PriceListId == request.PriceListId && pi.ItemId == parentId, cancellationToken);

            if (priceListItem == null)
            {
                priceListItem = new PriceListItem
                {
                    PriceListId = request.PriceListId,
                    ItemId = parentId,
                    UnitPrice = 0m,
                    CreatedAt = DateTime.UtcNow
                };
                _context.PriceListItems.Add(priceListItem);
                await _context.SaveChangesAsync(cancellationToken);
            }

            // مسح المكونات القديمة لهذا البند
            _context.PriceListItemComponents.RemoveRange(priceListItem.Components);

            // إضافة المكونات الجديدة
            foreach (var comp in parentEntry.Value)
            {
                _context.PriceListItemComponents.Add(new PriceListItemComponent
                {
                    PriceListItemId = priceListItem.Id,
                    ComponentItemId = comp.ComponentId,
                    Quantity = comp.Qty,
                    CreatedAt = DateTime.UtcNow
                });
            }
        }

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
