using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Inventory.UnitsOfMeasure.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Inventory.UnitsOfMeasure.Queries;

public class GetUnitOfMeasureByIdQuery : IRequest<UnitOfMeasureDto?>
{
    public int Id { get; set; }
}

public class GetUnitOfMeasureByIdQueryHandler : IRequestHandler<GetUnitOfMeasureByIdQuery, UnitOfMeasureDto?>
{
    private readonly IERPDbContext _context;
    public GetUnitOfMeasureByIdQueryHandler(IERPDbContext context) => _context = context;

    public async Task<UnitOfMeasureDto?> Handle(GetUnitOfMeasureByIdQuery request, CancellationToken cancellationToken)
    {
        var u = await _context.UnitsOfMeasure
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == request.Id, cancellationToken);

        if (u == null) return null;

        return new UnitOfMeasureDto
        {
            Id = u.Id,
            Code = u.Code,
            NameAr = u.NameAr,
            NameEn = u.NameEn,
            IsActive = u.IsActive
        };
    }
}
