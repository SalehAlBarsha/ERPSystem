using ClosedXML.Excel;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Inventory.PriceLists.DTOs;
using ERPSystem.Application.Common.Excel;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.Inventory.PriceLists.Commands;

public class ParsePriceListComponentsExcelCommand : IRequest<List<ParsedPriceListComponentDto>>
{
    public byte[] FileContent { get; set; } = Array.Empty<byte>();
    public string FileName { get; set; } = string.Empty;
}

public class ParsePriceListComponentsExcelCommandHandler : IRequestHandler<ParsePriceListComponentsExcelCommand, List<ParsedPriceListComponentDto>>
{
    private readonly PriceListComponentsExcelParser _parser;

    public ParsePriceListComponentsExcelCommandHandler(PriceListComponentsExcelParser parser)
    {
        _parser = parser;
    }

    public async Task<List<ParsedPriceListComponentDto>> Handle(ParsePriceListComponentsExcelCommand request, CancellationToken cancellationToken)
    {
        var result = await _parser.ParseAsync(request.FileContent, request.FileName, cancellationToken);
        if (!result.IsSuccess)
        {
            throw new InvalidOperationException(result.GlobalError);
        }
        return result.Items;
    }
}

public class PriceListComponentsExcelParser : ExcelParserBase<ParsedPriceListComponentDto>
{
    private readonly IERPDbContext _context;
    private Dictionary<string, string> _itemNamesByCode = new();
    private Dictionary<string, int> _itemIdsByCode = new();

    public PriceListComponentsExcelParser(IERPDbContext context, ILogger<PriceListComponentsExcelParser> logger) : base(logger)
    {
        _context = context;
    }

    protected override async Task LoadLookupsAsync(CancellationToken cancellationToken)
    {
        var items = await _context.Items
            .AsNoTracking()
            .Select(i => new { i.ItemCode, i.NameAr, i.Id })
            .ToListAsync(cancellationToken);

        _itemNamesByCode = items.ToDictionary(i => i.ItemCode.Trim().ToLower(), i => i.NameAr);
        _itemIdsByCode = items.ToDictionary(i => i.ItemCode.Trim().ToLower(), i => i.Id);
    }

    protected override ParsedPriceListComponentDto ParseRow(IXLRow row, int rowNumber)
    {
        var dto = new ParsedPriceListComponentDto();
        dto.ParentItemCode = row.Cell(1).GetString().Trim();
        dto.ComponentItemCode = row.Cell(2).GetString().Trim();
        dto.QuantityStr = row.Cell(3).GetString().Trim();

        return dto;
    }

    protected override void ValidateRow(ParsedPriceListComponentDto dto, HashSet<string> seenKeys)
    {
        if (string.IsNullOrEmpty(dto.ParentItemCode))
        {
            dto.AddError("كود الصنف الأب مطلوب.");
            return;
        }

        if (string.IsNullOrEmpty(dto.ComponentItemCode))
        {
            dto.AddError("كود الصنف المكون مطلوب.");
            return;
        }

        var normParent = dto.ParentItemCode.ToLower();
        var normComponent = dto.ComponentItemCode.ToLower();

        if (normParent == normComponent)
        {
            dto.AddError("لا يمكن إضافة الصنف كمكون لنفسه.");
        }

        if (_itemIdsByCode.TryGetValue(normParent, out var parentId))
        {
            dto.ParentItemId = parentId;
            dto.ParentItemName = _itemNamesByCode[normParent];
        }
        else
        {
            dto.AddError($"كود الصنف الأب '{dto.ParentItemCode}' غير موجود في النظام.");
        }

        if (_itemIdsByCode.TryGetValue(normComponent, out var compId))
        {
            dto.ComponentItemId = compId;
            dto.ComponentItemName = _itemNamesByCode[normComponent];
        }
        else
        {
            dto.AddError($"كود الصنف المكون '{dto.ComponentItemCode}' غير موجود في النظام.");
        }

        if (string.IsNullOrEmpty(dto.QuantityStr))
        {
            dto.AddError("الكمية مطلوبة.");
        }
        else if (decimal.TryParse(dto.QuantityStr, out var qty))
        {
            if (qty <= 0)
            {
                dto.AddError("الكمية يجب أن تكون أكبر من الصفر.");
            }
            else
            {
                dto.Quantity = qty;
            }
        }
        else
        {
            dto.AddError($"الكمية '{dto.QuantityStr}' غير صالحة.");
        }
    }

    protected override string? GetRowKey(ParsedPriceListComponentDto dto)
    {
        return $"{dto.ParentItemCode.Trim()}_{dto.ComponentItemCode.Trim()}";
    }
}
