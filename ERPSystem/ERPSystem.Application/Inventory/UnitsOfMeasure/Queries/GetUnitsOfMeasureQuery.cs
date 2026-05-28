using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Inventory.UnitsOfMeasure.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Inventory.UnitsOfMeasure.Queries;

public class GetUnitsOfMeasureQuery : IRequest<List<UnitOfMeasureDto>> { }

public class GetUnitsOfMeasureQueryHandler : IRequestHandler<GetUnitsOfMeasureQuery, List<UnitOfMeasureDto>>
{
    private readonly IERPDbContext _context;
    public GetUnitsOfMeasureQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<UnitOfMeasureDto>> Handle(GetUnitsOfMeasureQuery request, CancellationToken cancellationToken)
    {
        return await _context.UnitsOfMeasure
            .AsNoTracking()
            .OrderBy(u => u.Code)
            .Select(u => new UnitOfMeasureDto
            {
                Id = u.Id,
                Code = u.Code,
                NameAr = u.NameAr,
                NameEn = u.NameEn,
                IsActive = u.IsActive
            })
            .ToListAsync(cancellationToken);
    }
}
