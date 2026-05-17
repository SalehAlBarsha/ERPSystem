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
        if (await _context.CostCenters.AnyAsync(c => c.Code == request.Code, cancellationToken))
            throw new Exception($"رمز مركز التكلفة '{request.Code}' موجود مسبقاً.");

        var cc = new CostCenter
        {
            Code = request.Code,
            NameAr = request.NameAr,
            NameEn = request.NameEn,
            ParentId = request.ParentId,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        _context.CostCenters.Add(cc);
        await _context.SaveChangesAsync(cancellationToken);
        return cc.Id;
    }
}
