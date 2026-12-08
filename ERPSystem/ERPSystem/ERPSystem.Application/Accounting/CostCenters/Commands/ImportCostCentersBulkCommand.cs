using ERPSystem.Application.Accounting.CostCenters.DTOs;
using ERPSystem.Application.Common.Excel;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ERPSystem.Application.Accounting.CostCenters.Commands;

public class ImportCostCentersBulkCommand : IRequest<ExcelImportResult>
{
    public List<ParsedCostCenterDto> CostCenters { get; set; } = new();
    public string FileName { get; set; } = string.Empty;
    public string ImportedBy { get; set; } = string.Empty;
    public Func<int, int, string, Task>? OnProgress { get; set; }
}

public class ImportCostCentersBulkCommandHandler : IRequestHandler<ImportCostCentersBulkCommand, ExcelImportResult>
{
    private readonly CostCentersExcelImportService _importService;

    public ImportCostCentersBulkCommandHandler(CostCentersExcelImportService importService)
    {
        _importService = importService;
    }

    public async Task<ExcelImportResult> Handle(ImportCostCentersBulkCommand request, CancellationToken cancellationToken)
    {
        return await _importService.ImportAsync(
            request.CostCenters,
            request.FileName,
            request.ImportedBy,
            request.OnProgress,
            cancellationToken);
    }
}

public class CostCentersExcelImportService : ExcelImportServiceBase<ParsedCostCenterDto>
{
    private Dictionary<string, int> _existingCostCenterIds = new();
    private HashSet<string> _unresolvableCodes = new();

    protected override string ModuleName => "CostCenters";

    public CostCentersExcelImportService(IERPDbContext context, ILogger<CostCentersExcelImportService> logger)
        : base(context, logger)
    {
    }

    protected override async Task PreImportSetupAsync(List<ParsedCostCenterDto> validItems, CancellationToken cancellationToken)
    {
        _existingCostCenterIds = await _context.CostCenters
            .AsNoTracking()
            .ToDictionaryAsync(c => c.Code.Trim().ToLower(), c => c.Id, cancellationToken);

        _unresolvableCodes.Clear();

        // Topological sort so parents are processed before children
        var sorted = new List<ParsedCostCenterDto>();
        var remaining = new List<ParsedCostCenterDto>(validItems);
        var processedCodes = _existingCostCenterIds.Keys.ToHashSet();

        int previousCount = -1;
        while (remaining.Count > 0 && remaining.Count != previousCount)
        {
            previousCount = remaining.Count;
            for (int i = remaining.Count - 1; i >= 0; i--)
            {
                var item = remaining[i];
                if (string.IsNullOrWhiteSpace(item.ParentCode) || processedCodes.Contains(item.ParentCode.Trim().ToLower()))
                {
                    sorted.Add(item);
                    processedCodes.Add(item.Code.Trim().ToLower());
                    remaining.RemoveAt(i);
                }
            }
        }

        if (remaining.Count > 0)
        {
            foreach (var rem in remaining)
            {
                _unresolvableCodes.Add(rem.Code.Trim().ToLower());
            }
            sorted.AddRange(remaining);
        }

        validItems.Clear();
        validItems.AddRange(sorted);
    }

    protected override async Task<bool?> ProcessItemAsync(ParsedCostCenterDto dto, CancellationToken cancellationToken)
    {
        var key = dto.Code.Trim().ToLower();
        if (_unresolvableCodes.Contains(key))
            throw new Exception($"مركز التكلفة '{dto.Code}' يحتوي على ارتباط دائري أو مركز أب مفقود ({dto.ParentCode}).");

        if (string.IsNullOrWhiteSpace(dto.NameAr))
            throw new Exception($"اسم مركز التكلفة بالعربية مطلوب للرمز '{dto.Code}'.");

        int? parentId = null;
        if (!string.IsNullOrWhiteSpace(dto.ParentCode))
        {
            var normParent = dto.ParentCode.Trim().ToLower();
            if (!_existingCostCenterIds.TryGetValue(normParent, out var pId))
                throw new Exception($"المركز الأب '{dto.ParentCode}' غير موجود لمركز التكلفة '{dto.Code}'.");

            var parent = await _context.CostCenters.FindAsync(new object[] { pId }, cancellationToken)
                ?? throw new Exception($"المركز الأب '{dto.ParentCode}' غير موجود.");

            if (!parent.IsActive)
                throw new Exception($"المركز الأب '{parent.NameAr}' غير نشط.");

            parentId = parent.Id;
        }

        if (_existingCostCenterIds.TryGetValue(key, out var existingId))
        {
            var existing = await _context.CostCenters.FindAsync(new object[] { existingId }, cancellationToken)
                ?? throw new Exception($"مركز التكلفة '{dto.Code}' غير موجود.");

            if (parentId == existingId)
                throw new Exception($"لا يمكن جعل مركز التكلفة '{dto.Code}' أباً لنفسه.");

            if (parentId.HasValue && existing.ParentId != parentId)
            {
                // Prevent circular parent chain
                var all = await _context.CostCenters.AsNoTracking().Select(c => new { c.Id, c.ParentId }).ToListAsync(cancellationToken);
                var parentMap = all.ToDictionary(c => c.Id, c => c.ParentId);
                int? cur = parentId;
                var visited = new HashSet<int>();
                while (cur.HasValue)
                {
                    if (cur.Value == existingId)
                        throw new Exception($"لا يمكن اختيار مركز تكلفة فرعي كمركز أب لـ '{dto.Code}' (ارتباط دائري).");
                    if (!visited.Add(cur.Value)) break;
                    parentMap.TryGetValue(cur.Value, out cur);
                }

                bool parentHasLines = await _context.JournalEntryLines.AnyAsync(l => l.CostCenterId == parentId.Value, cancellationToken);
                if (parentHasLines)
                    throw new Exception($"لا يمكن جعل المركز الأب '{dto.ParentCode}' مركزاً رئيسياً لوجود قيود مسجلة عليه.");
            }

            if (!dto.IsActive && existing.IsActive)
            {
                bool hasActiveChildren = await _context.CostCenters.AnyAsync(c => c.ParentId == existingId && c.IsActive, cancellationToken);
                if (hasActiveChildren)
                    throw new Exception($"لا يمكن تعطيل مركز التكلفة '{dto.Code}' لوجود مراكز فرعية نشطة تحته.");
            }

            existing.NameAr = dto.NameAr.Trim();
            existing.NameEn = dto.NameEn?.Trim() ?? string.Empty;
            existing.ParentId = parentId;
            existing.IsActive = dto.IsActive;
            existing.UpdatedAt = DateTime.UtcNow;

            return true;
        }
        else
        {
            if (parentId.HasValue)
            {
                bool parentHasLines = await _context.JournalEntryLines.AnyAsync(l => l.CostCenterId == parentId.Value, cancellationToken);
                if (parentHasLines)
                    throw new Exception($"لا يمكن جعل المركز الأب '{dto.ParentCode}' مركزاً رئيسياً لوجود قيود مسجلة عليه.");
            }

            var entity = new CostCenter
            {
                Code = dto.Code.Trim(),
                NameAr = dto.NameAr.Trim(),
                NameEn = dto.NameEn?.Trim() ?? string.Empty,
                ParentId = parentId,
                IsActive = dto.IsActive,
                CreatedAt = DateTime.UtcNow
            };
            _context.CostCenters.Add(entity);
            await _context.SaveChangesAsync(cancellationToken);
            _existingCostCenterIds[key] = entity.Id;
            return false;
        }
    }

    protected override string GetItemDisplayKey(ParsedCostCenterDto dto) => dto.Code;
}
