using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Inventory.PriceLists.DTOs;
using ERPSystem.Domain.Inventory.Entities;
using ERPSystem.Domain.Inventory.Enums;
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

public class CreatePriceListCommand : IRequest<int>
{
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string? NameEn { get; set; }
    public PriceListType Type { get; set; }
    public bool IsDefault { get; set; }
    public decimal? MarkupPercentage { get; set; }
    public decimal? DiscountPercentage { get; set; }
    public int? BasePriceListId { get; set; }
    public DateTime? ValidFrom { get; set; }
    public DateTime? ValidTo { get; set; }
}

public class CreatePriceListCommandHandler : IRequestHandler<CreatePriceListCommand, int>
{
    private readonly IERPDbContext _context;
    public CreatePriceListCommandHandler(IERPDbContext context) => _context = context;

    public async Task<int> Handle(CreatePriceListCommand request, CancellationToken cancellationToken)
    {
        if (await _context.PriceLists.AnyAsync(p => p.Code == request.Code, cancellationToken))
            throw new Exception("كود قائمة الأسعار موجود مسبقاً.");

        if (request.ValidFrom.HasValue && request.ValidTo.HasValue && request.ValidFrom.Value > request.ValidTo.Value)
            throw new Exception("تاريخ بداية الصلاحية يجب أن يكون قبل تاريخ النهاية.");

        if (request.MarkupPercentage.HasValue && request.MarkupPercentage.Value < 0)
            throw new Exception("نسبة هامش الربح لا يمكن أن تكون سالبة.");

        if (request.DiscountPercentage.HasValue && (request.DiscountPercentage.Value < 0 || request.DiscountPercentage.Value > 1))
            throw new Exception("نسبة الخصم يجب أن تكون بين 0 و 1 (مثال: 0.10 لـ 10%).");

        if (request.IsDefault)
        {
            // Reset existing defaults
            var defaults = await _context.PriceLists.Where(p => p.IsDefault).ToListAsync(cancellationToken);
            foreach (var d in defaults) d.IsDefault = false;
        }

        var entity = new PriceList
        {
            Code = request.Code,
            NameAr = request.NameAr,
            NameEn = request.NameEn,
            Type = request.Type,
            IsDefault = request.IsDefault,
            IsActive = true,
            MarkupPercentage = request.MarkupPercentage,
            DiscountPercentage = request.DiscountPercentage,
            BasePriceListId = request.BasePriceListId,
            ValidFrom = request.ValidFrom,
            ValidTo = request.ValidTo,
            CreatedAt = DateTime.UtcNow
        };

        _context.PriceLists.Add(entity);
        await _context.SaveChangesAsync(cancellationToken);
        return entity.Id;
    }
}

public class UpdatePriceListCommand : IRequest<bool>
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string? NameEn { get; set; }
    public bool IsActive { get; set; }
    public bool IsDefault { get; set; }
    public decimal? MarkupPercentage { get; set; }
    public decimal? DiscountPercentage { get; set; }
    public int? BasePriceListId { get; set; }
    public DateTime? ValidFrom { get; set; }
    public DateTime? ValidTo { get; set; }
}

public class UpdatePriceListCommandHandler : IRequestHandler<UpdatePriceListCommand, bool>
{
    private readonly IERPDbContext _context;
    public UpdatePriceListCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(UpdatePriceListCommand request, CancellationToken cancellationToken)
    {
        var entity = await _context.PriceLists.FindAsync(new object[] { request.Id }, cancellationToken)
            ?? throw new Exception("قائمة الأسعار غير موجودة.");

        if (await _context.PriceLists.AnyAsync(p => p.Code == request.Code && p.Id != request.Id, cancellationToken))
            throw new Exception("كود قائمة الأسعار موجود مسبقاً.");

        if (request.BasePriceListId == request.Id)
            throw new Exception("لا يمكن أن تكون قائمة الأسعار مرجعاً لنفسها.");

        if (request.BasePriceListId.HasValue)
        {
            var allBaseLinks = await _context.PriceLists
                .AsNoTracking()
                .Select(p => new { p.Id, p.BasePriceListId })
                .ToDictionaryAsync(p => p.Id, p => p.BasePriceListId, cancellationToken);

            var currId = request.BasePriceListId;
            var visited = new HashSet<int> { request.Id };
            while (currId.HasValue)
            {
                if (!visited.Add(currId.Value))
                    throw new Exception("لا يمكن ربط القائمة بقائمة أساسية تؤدي إلى حلقة دائرية.");
                currId = allBaseLinks.GetValueOrDefault(currId.Value);
            }
        }

        if (request.ValidFrom.HasValue && request.ValidTo.HasValue && request.ValidFrom.Value > request.ValidTo.Value)
            throw new Exception("تاريخ بداية الصلاحية يجب أن يكون قبل تاريخ النهاية.");

        if (request.MarkupPercentage.HasValue && request.MarkupPercentage.Value < 0)
            throw new Exception("نسبة هامش الربح لا يمكن أن تكون سالبة.");

        if (request.DiscountPercentage.HasValue && (request.DiscountPercentage.Value < 0 || request.DiscountPercentage.Value > 1))
            throw new Exception("نسبة الخصم يجب أن تكون بين 0 و 1 (مثال: 0.10 لـ 10%).");

        if (request.IsDefault && !entity.IsDefault)
        {
            var defaults = await _context.PriceLists.Where(p => p.IsDefault && p.Id != request.Id).ToListAsync(cancellationToken);
            foreach (var d in defaults) d.IsDefault = false;
        }

        entity.Code = request.Code;
        entity.NameAr = request.NameAr;
        entity.NameEn = request.NameEn;
        entity.IsActive = request.IsActive;
        entity.IsDefault = request.IsDefault;
        entity.MarkupPercentage = request.MarkupPercentage;
        entity.DiscountPercentage = request.DiscountPercentage;
        entity.BasePriceListId = request.BasePriceListId;
        entity.ValidFrom = request.ValidFrom;
        entity.ValidTo = request.ValidTo;
        entity.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}

public class SetPriceListItemsCommand : IRequest<bool>
{
    public int PriceListId { get; set; }
    public List<PriceListItemDto> Items { get; set; } = new();
}

public class SetPriceListItemsCommandHandler : IRequestHandler<SetPriceListItemsCommand, bool>
{
    private readonly IERPDbContext _context;
    public SetPriceListItemsCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(SetPriceListItemsCommand request, CancellationToken cancellationToken)
    {
        var priceList = await _context.PriceLists.Include(p => p.Items)
            .FirstOrDefaultAsync(p => p.Id == request.PriceListId, cancellationToken)
            ?? throw new Exception("قائمة الأسعار غير موجودة.");

        // Update existing items in place to preserve PriceListItemComponents; remove only omitted items
        var incomingByItem = request.Items
            .GroupBy(i => i.ItemId)
            .ToDictionary(g => g.Key, g => g.Last());

        var toRemove = priceList.Items.Where(existing => !incomingByItem.ContainsKey(existing.ItemId)).ToList();
        if (toRemove.Any())
        {
            _context.PriceListItems.RemoveRange(toRemove);
        }

        var existingByItem = priceList.Items.ToDictionary(e => e.ItemId);
        foreach (var kvp in incomingByItem)
        {
            var item = kvp.Value;
            if (existingByItem.TryGetValue(item.ItemId, out var existing))
            {
                existing.UnitPrice = item.UnitPrice;
                existing.MinQuantity = item.MinQuantity;
                existing.MaxDiscount = item.MaxDiscount;
                existing.UpdatedAt = DateTime.UtcNow;
            }
            else
            {
                priceList.Items.Add(new PriceListItem
                {
                    ItemId = item.ItemId,
                    UnitPrice = item.UnitPrice,
                    MinQuantity = item.MinQuantity,
                    MaxDiscount = item.MaxDiscount,
                    CreatedAt = DateTime.UtcNow
                });
            }
        }

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}

public class DeletePriceListCommand : IRequest<bool>
{
    public int Id { get; set; }
}

public class DeletePriceListCommandHandler : IRequestHandler<DeletePriceListCommand, bool>
{
    private readonly IERPDbContext _context;
    public DeletePriceListCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(DeletePriceListCommand request, CancellationToken cancellationToken)
    {
        var entity = await _context.PriceLists.FindAsync(new object[] { request.Id }, cancellationToken)
            ?? throw new Exception("قائمة الأسعار غير موجودة.");

        if (entity.IsDefault)
            throw new Exception("لا يمكن حذف قائمة الأسعار الافتراضية للنظام.");

        if (await _context.PosConfigs.AnyAsync(c => c.DefaultPriceListId == request.Id, cancellationToken))
            throw new Exception("لا يمكن حذف قائمة الأسعار لأنها مربوطة بنقاط بيع مفعلة.");

        _context.PriceLists.Remove(entity);
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}

public class UploadPriceListExcelCommand : IRequest<bool>
{
    public int PriceListId { get; set; }
    public byte[] ExcelData { get; set; } = Array.Empty<byte>();
}

public class UploadPriceListExcelCommandHandler : IRequestHandler<UploadPriceListExcelCommand, bool>
{
    private readonly IERPDbContext _context;
    public UploadPriceListExcelCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(UploadPriceListExcelCommand request, CancellationToken cancellationToken)
    {
        var priceList = await _context.PriceLists.Include(p => p.Items)
            .FirstOrDefaultAsync(p => p.Id == request.PriceListId, cancellationToken)
            ?? throw new Exception("قائمة الأسعار غير موجودة.");

        if (priceList.Type == PriceListType.Dynamic)
            throw new Exception("لا يمكن تحديث أسعار قائمة ديناميكية يدوياً.");

        using var stream = new MemoryStream(request.ExcelData);
        using var workbook = new XLWorkbook(stream);
        var worksheet = workbook.Worksheets.FirstOrDefault()
            ?? throw new Exception("ملف الاكسل فارغ ولا يحتوي على أوراق عمل.");

        var rows = worksheet.RowsUsed().Skip(1);
        var firstRow = worksheet.FirstRowUsed();
        int codeCol = -1, barcodeCol = -1, priceCol = -1, minQtyCol = -1, maxDiscountCol = -1;

        for (int col = 1; col <= firstRow.LastCellUsed().Address.ColumnNumber; col++)
        {
            var header = firstRow.Cell(col).Value.ToString().Trim().ToLower();
            if (header == "code" || header == "itemcode" || header == "كود الصنف" || header == "كود" || header == "رمز الصنف")
                codeCol = col;
            else if (header == "barcode" || header == "الباركود" || header == "باركود")
                barcodeCol = col;
            else if (header == "price" || header == "unitprice" || header == "السعر" || header == "سعر البيع" || header == "سعر")
                priceCol = col;
            else if (header == "minquantity" || header == "minqty" || header == "الحد الأدنى للكمية" || header == "أقل كمية")
                minQtyCol = col;
            else if (header == "maxdiscount" || header == "أقصى خصم" || header == "الحد الأقصى للخصم")
                maxDiscountCol = col;
        }

        if (codeCol == -1 && barcodeCol == -1)
            throw new Exception("يجب أن يحتوي الملف على عمود الكود (Code) أو الباركود (Barcode) لتعريف الأصناف.");

        if (priceCol == -1)
            throw new Exception("يجب أن يحتوي الملف على عمود السعر (Price) لتحديث الأسعار.");

        var items = await _context.Items.Include(i => i.Barcodes).ToListAsync(cancellationToken);
        var itemsByCode = items.ToDictionary(i => i.ItemCode.Trim().ToLower(), i => i);
        var itemsByBarcode = new Dictionary<string, Item>();
        foreach (var item in items)
        {
            if (!string.IsNullOrEmpty(item.Barcode))
                itemsByBarcode[item.Barcode.Trim().ToLower()] = item;
            foreach (var b in item.Barcodes)
                if (!string.IsNullOrEmpty(b.Barcode))
                    itemsByBarcode[b.Barcode.Trim().ToLower()] = item;
        }

        var newItems = new List<PriceListItem>();

        foreach (var row in rows)
        {
            Item? item = null;
            string codeVal = codeCol != -1 ? row.Cell(codeCol).Value.ToString().Trim() : "";
            string barcodeVal = barcodeCol != -1 ? row.Cell(barcodeCol).Value.ToString().Trim() : "";

            if (!string.IsNullOrEmpty(barcodeVal) && itemsByBarcode.TryGetValue(barcodeVal.ToLower(), out var itemByB))
                item = itemByB;
            else if (!string.IsNullOrEmpty(codeVal) && itemsByCode.TryGetValue(codeVal.ToLower(), out var itemByC))
                item = itemByC;

            if (item == null)
                throw new Exception($"الصنف بالكود '{codeVal}' أو الباركود '{barcodeVal}' غير موجود في النظام.");

            var priceStr = row.Cell(priceCol).Value.ToString();
            if (!decimal.TryParse(priceStr, out decimal price) || price < 0)
                throw new Exception($"سعر غير صالح في سطر الصنف {item.NameAr}: '{priceStr}'");

            decimal? minQty = null;
            if (minQtyCol != -1)
            {
                var minQtyStr = row.Cell(minQtyCol).Value.ToString();
                if (decimal.TryParse(minQtyStr, out decimal mq)) minQty = mq;
            }

            decimal? maxDiscount = null;
            if (maxDiscountCol != -1)
            {
                var maxDiscountStr = row.Cell(maxDiscountCol).Value.ToString();
                if (decimal.TryParse(maxDiscountStr, out decimal md)) maxDiscount = md;
            }

            newItems.Add(new PriceListItem
            {
                PriceListId = request.PriceListId,
                ItemId = item.Id,
                UnitPrice = price,
                MinQuantity = minQty,
                MaxDiscount = maxDiscount,
                CreatedAt = DateTime.UtcNow
            });
        }

        var incomingByItem = newItems.GroupBy(x => x.ItemId).ToDictionary(g => g.Key, g => g.Last());
        var toRemove = priceList.Items.Where(existing => !incomingByItem.ContainsKey(existing.ItemId)).ToList();
        if (toRemove.Any())
        {
            _context.PriceListItems.RemoveRange(toRemove);
        }

        var existingByItem = priceList.Items.ToDictionary(e => e.ItemId);
        foreach (var kvp in incomingByItem)
        {
            var newItem = kvp.Value;
            if (existingByItem.TryGetValue(newItem.ItemId, out var existing))
            {
                existing.UnitPrice = newItem.UnitPrice;
                existing.MinQuantity = newItem.MinQuantity;
                existing.MaxDiscount = newItem.MaxDiscount;
                existing.UpdatedAt = DateTime.UtcNow;
            }
            else
            {
                priceList.Items.Add(newItem);
            }
        }

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
