using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.CostCenters;

// DTO
public class CostCenterDto
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public int? ParentId { get; set; }
    public bool IsActive { get; set; }
}

// Query
public class GetCostCentersQuery : IRequest<List<CostCenterDto>> { }

public class GetCostCentersQueryHandler : IRequestHandler<GetCostCentersQuery, List<CostCenterDto>>
{
    private readonly IERPDbContext _context;
    public GetCostCentersQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<CostCenterDto>> Handle(GetCostCentersQuery request, CancellationToken cancellationToken)
    {
        return await _context.CostCenters
            .OrderBy(c => c.Code)
            .Select(c => new CostCenterDto
            {
                Id = c.Id, Code = c.Code, NameAr = c.NameAr, NameEn = c.NameEn,
                ParentId = c.ParentId, IsActive = c.IsActive
            })
            .ToListAsync(cancellationToken);
    }
}

// Create Command
public class CreateCostCenterCommand : IRequest<int>
{
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public int? ParentId { get; set; }
}

public class CreateCostCenterCommandHandler : IRequestHandler<CreateCostCenterCommand, int>
{
    private readonly IERPDbContext _context;
    public CreateCostCenterCommandHandler(IERPDbContext context) => _context = context;

    public async Task<int> Handle(CreateCostCenterCommand request, CancellationToken cancellationToken)
    {
        var code = request.Code?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(code))
            throw new Exception("رمز مركز التكلفة مطلوب.");
        if (string.IsNullOrWhiteSpace(request.NameAr))
            throw new Exception("اسم مركز التكلفة بالعربية مطلوب.");

        if (await _context.CostCenters.AnyAsync(c => c.Code == code, cancellationToken))
            throw new Exception($"رمز مركز التكلفة '{code}' موجود مسبقاً.");

        if (request.ParentId.HasValue)
        {
            var parent = await _context.CostCenters.FindAsync(new object[] { request.ParentId.Value }, cancellationToken);
            if (parent == null)
                throw new Exception("مركز التكلفة الأب غير موجود.");
            if (!parent.IsActive)
                throw new Exception("مركز التكلفة الأب غير نشط.");

            bool parentHasLines = await _context.JournalEntryLines.AnyAsync(l => l.CostCenterId == parent.Id, cancellationToken);
            if (parentHasLines)
                throw new Exception($"لا يمكن جعل مركز التكلفة '{parent.NameAr}' مركزاً رئيسياً لوجود قيود مسجلة عليه.");
        }

        var cc = new CostCenter
        {
            Code = code,
            NameAr = request.NameAr.Trim(),
            NameEn = request.NameEn?.Trim() ?? string.Empty,
            ParentId = request.ParentId,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        _context.CostCenters.Add(cc);
        await _context.SaveChangesAsync(cancellationToken);
        return cc.Id;
    }
}

public class UpdateCostCenterCommand : IRequest<bool>
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public int? ParentId { get; set; }
    public bool IsActive { get; set; } = true;
}

public class UpdateCostCenterCommandHandler : IRequestHandler<UpdateCostCenterCommand, bool>
{
    private readonly IERPDbContext _context;
    public UpdateCostCenterCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(UpdateCostCenterCommand request, CancellationToken cancellationToken)
    {
        var cc = await _context.CostCenters.FindAsync(new object[] { request.Id }, cancellationToken);
        if (cc == null) throw new Exception("مركز التكلفة غير موجود.");

        var code = request.Code?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(code))
            throw new Exception("رمز مركز التكلفة مطلوب.");
        if (string.IsNullOrWhiteSpace(request.NameAr))
            throw new Exception("اسم مركز التكلفة بالعربية مطلوب.");

        if (await _context.CostCenters.AnyAsync(c => c.Code == code && c.Id != request.Id, cancellationToken))
            throw new Exception($"رمز مركز التكلفة '{code}' موجود مسبقاً.");

        if (request.ParentId == request.Id)
            throw new Exception("لا يمكن جعل مركز التكلفة أباً لنفسه.");

        if (request.ParentId.HasValue)
        {
            var all = await _context.CostCenters.AsNoTracking().ToListAsync(cancellationToken);
            var parent = all.FirstOrDefault(c => c.Id == request.ParentId.Value);
            if (parent == null) throw new Exception("مركز التكلفة الأب غير موجود.");

            // Prevent circular parent chain
            int? cur = parent.ParentId;
            var visited = new HashSet<int> { parent.Id };
            while (cur.HasValue)
            {
                if (cur.Value == request.Id)
                    throw new Exception("لا يمكن اختيار مركز تكلفة فرعي كمركز أب (ارتباط دائري).");
                if (!visited.Add(cur.Value)) break;
                cur = all.FirstOrDefault(c => c.Id == cur.Value)?.ParentId;
            }

            if (cc.ParentId != request.ParentId)
            {
                bool parentHasLines = await _context.JournalEntryLines.AnyAsync(l => l.CostCenterId == parent.Id, cancellationToken);
                if (parentHasLines)
                    throw new Exception($"لا يمكن جعل مركز التكلفة '{parent.NameAr}' مركزاً رئيسياً لوجود قيود مسجلة عليه.");
            }
        }

        if (!request.IsActive && cc.IsActive)
        {
            bool hasActiveChildren = await _context.CostCenters.AnyAsync(c => c.ParentId == request.Id && c.IsActive, cancellationToken);
            if (hasActiveChildren)
                throw new Exception("لا يمكن تعطيل مركز التكلفة لوجود مراكز فرعية نشطة تحته.");
        }

        cc.Code = code;
        cc.NameAr = request.NameAr.Trim();
        cc.NameEn = request.NameEn?.Trim() ?? string.Empty;
        cc.ParentId = request.ParentId;
        cc.IsActive = request.IsActive;
        cc.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}

public class DeleteCostCenterCommand : IRequest<bool>
{
    public int Id { get; set; }
}

public class DeleteCostCenterCommandHandler : IRequestHandler<DeleteCostCenterCommand, bool>
{
    private readonly IERPDbContext _context;
    public DeleteCostCenterCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(DeleteCostCenterCommand request, CancellationToken cancellationToken)
    {
        var cc = await _context.CostCenters.FindAsync(new object[] { request.Id }, cancellationToken);
        if (cc == null) throw new Exception("مركز التكلفة غير موجود.");

        if (await _context.CostCenters.AnyAsync(c => c.ParentId == request.Id, cancellationToken))
            throw new Exception("لا يمكن حذف مركز التكلفة لوجود مراكز فرعية تابعة له.");

        if (await _context.JournalEntryLines.AnyAsync(l => l.CostCenterId == request.Id, cancellationToken))
            throw new Exception("لا يمكن حذف مركز التكلفة لارتباطه بقيود يومية.");

        if (await _context.VoucherLines.AnyAsync(l => l.CostCenterId == request.Id, cancellationToken))
            throw new Exception("لا يمكن حذف مركز التكلفة لارتباطه بسندات.");

        if (await _context.FiscalYearOpeningBalances.AnyAsync(ob => ob.CostCenterId == request.Id, cancellationToken))
            throw new Exception("لا يمكن حذف مركز التكلفة لارتباطه بأرصدة افتتاحية.");

        if (await _context.InventoryMovements.AnyAsync(m => m.CostCenterId == request.Id, cancellationToken))
            throw new Exception("لا يمكن حذف مركز التكلفة لارتباطه بحركات مخزنية.");

        _context.CostCenters.Remove(cc);
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
