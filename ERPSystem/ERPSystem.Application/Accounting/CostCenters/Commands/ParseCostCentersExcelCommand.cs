using ClosedXML.Excel;
using ERPSystem.Application.Accounting.CostCenters.DTOs;
using ERPSystem.Application.Common.Excel;
using ERPSystem.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ERPSystem.Application.Accounting.CostCenters.Commands;

public class ParseCostCentersExcelCommand : IRequest<List<ParsedCostCenterDto>>
{
    public byte[] FileContent { get; set; } = Array.Empty<byte>();
    public string FileName { get; set; } = string.Empty;
}

public class ParseCostCentersExcelCommandHandler : IRequestHandler<ParseCostCentersExcelCommand, List<ParsedCostCenterDto>>
{
    private readonly CostCentersExcelParser _parser;

    public ParseCostCentersExcelCommandHandler(CostCentersExcelParser parser)
    {
        _parser = parser;
    }

    public async Task<List<ParsedCostCenterDto>> Handle(ParseCostCentersExcelCommand request, CancellationToken cancellationToken)
    {
        var result = await _parser.ParseAsync(request.FileContent, request.FileName, cancellationToken);
        if (!result.IsSuccess)
        {
            throw new InvalidOperationException(result.GlobalError);
        }
        return result.Items;
    }
}

public class CostCentersExcelParser : ExcelParserBase<ParsedCostCenterDto>
{
    private readonly IERPDbContext _context;
    private Dictionary<string, CostCenterLookupDto> _dbCostCenters = new();

    public CostCentersExcelParser(IERPDbContext context, ILogger<CostCentersExcelParser> logger) : base(logger)
    {
        _context = context;
    }

    private class CostCenterLookupDto
    {
        public int Id { get; set; }
        public string NameAr { get; set; } = string.Empty;
        public string NameEn { get; set; } = string.Empty;
        public string? ParentCode { get; set; }
        public bool IsActive { get; set; }
    }

    protected override async Task LoadLookupsAsync(CancellationToken cancellationToken)
    {
        var all = await _context.CostCenters
            .AsNoTracking()
            .Select(c => new
            {
                c.Id,
                c.Code,
                c.NameAr,
                c.NameEn,
                c.ParentId,
                c.IsActive
            })
            .ToListAsync(cancellationToken);

        var codeById = all.ToDictionary(c => c.Id, c => c.Code);

        _dbCostCenters = all.ToDictionary(
            c => c.Code.Trim().ToLower(),
            c => new CostCenterLookupDto
            {
                Id = c.Id,
                NameAr = c.NameAr,
                NameEn = c.NameEn,
                ParentCode = c.ParentId.HasValue && codeById.TryGetValue(c.ParentId.Value, out var pCode) ? pCode : null,
                IsActive = c.IsActive
            });
    }

    protected override ParsedCostCenterDto ParseRow(IXLRow row, int rowNumber)
    {
        var dto = new ParsedCostCenterDto();
        dto.Code = row.Cell(1).GetString().Trim();
        dto.NameAr = row.Cell(2).GetString().Trim();
        dto.NameEn = row.Cell(3).GetString().Trim();
        dto.ParentCode = row.Cell(4).GetString().Trim();
        var isActiveStr = row.Cell(5).GetString().Trim();

        if (string.IsNullOrWhiteSpace(isActiveStr))
        {
            dto.IsActive = true;
        }
        else if (isActiveStr.Equals("نعم", StringComparison.OrdinalIgnoreCase) ||
                 isActiveStr.Equals("نشط", StringComparison.OrdinalIgnoreCase) ||
                 isActiveStr.Equals("true", StringComparison.OrdinalIgnoreCase) ||
                 isActiveStr.Equals("1"))
        {
            dto.IsActive = true;
        }
        else if (isActiveStr.Equals("لا", StringComparison.OrdinalIgnoreCase) ||
                 isActiveStr.Equals("غير نشط", StringComparison.OrdinalIgnoreCase) ||
                 isActiveStr.Equals("false", StringComparison.OrdinalIgnoreCase) ||
                 isActiveStr.Equals("0"))
        {
            dto.IsActive = false;
        }
        else
        {
            dto.AddError($"قيمة الحالة '{isActiveStr}' غير صالحة. استخدم: نعم أو لا.");
        }

        return dto;
    }

    protected override void ValidateRow(ParsedCostCenterDto dto, HashSet<string> seenKeys)
    {
        if (string.IsNullOrWhiteSpace(dto.Code))
        {
            dto.AddError("رمز مركز التكلفة مطلوب.");
            return;
        }

        var normCode = dto.Code.Trim().ToLower();

        if (_dbCostCenters.TryGetValue(normCode, out var existing))
        {
            dto.IsUpdate = true;
            dto.AddWarning("رمز مركز التكلفة موجود مسبقاً، سيتم تحديث بياناته.");
            dto.ExistingNameAr = existing.NameAr;
            dto.ExistingNameEn = existing.NameEn;
            dto.ExistingParentCode = existing.ParentCode;
            dto.ExistingIsActive = existing.IsActive;
        }

        if (string.IsNullOrWhiteSpace(dto.NameAr))
        {
            dto.AddError("اسم مركز التكلفة (عربي) مطلوب.");
        }

        if (!string.IsNullOrWhiteSpace(dto.ParentCode))
        {
            var normParentCode = dto.ParentCode.Trim().ToLower();
            if (normParentCode == normCode)
            {
                dto.AddError("لا يمكن جعل مركز التكلفة أباً لنفسه.");
            }
            else if (!_dbCostCenters.ContainsKey(normParentCode) && !seenKeys.Contains(normParentCode))
            {
                dto.AddError($"رمز المركز الأب '{dto.ParentCode}' غير موجود في النظام ولم يتم تعريفه في السطور السابقة.");
            }
        }
    }

    protected override string? GetRowKey(ParsedCostCenterDto dto) => dto.Code;
}
