using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.HR.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.HR.EmployeeAssets.Queries;

public class GetEmployeeAssetsQuery : IRequest<List<EmployeeAsset>>
{
    public int? EmployeeId { get; set; }
}

public class GetEmployeeAssetsQueryHandler : IRequestHandler<GetEmployeeAssetsQuery, List<EmployeeAsset>>
{
    private readonly IERPDbContext _context;

    public GetEmployeeAssetsQueryHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<List<EmployeeAsset>> Handle(GetEmployeeAssetsQuery request, CancellationToken cancellationToken)
    {
        var query = _context.EmployeeAssets.AsQueryable();

        if (request.EmployeeId.HasValue)
        {
            query = query.Where(a => a.EmployeeId == request.EmployeeId.Value);
        }

        return await query
            .OrderByDescending(a => a.HandoverDate)
            .ToListAsync(cancellationToken);
    }
}
