using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.HR.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.HR.EmployeeDocuments.Queries;

public class GetEmployeeDocumentsQuery : IRequest<List<EmployeeDocument>>
{
    public int? EmployeeId { get; set; }
}

public class GetEmployeeDocumentsQueryHandler : IRequestHandler<GetEmployeeDocumentsQuery, List<EmployeeDocument>>
{
    private readonly IERPDbContext _context;

    public GetEmployeeDocumentsQueryHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<List<EmployeeDocument>> Handle(GetEmployeeDocumentsQuery request, CancellationToken cancellationToken)
    {
        var query = _context.EmployeeDocuments.AsQueryable();

        if (request.EmployeeId.HasValue)
        {
            query = query.Where(d => d.EmployeeId == request.EmployeeId.Value);
        }

        return await query
            .OrderBy(d => d.ExpiryDate)
            .ToListAsync(cancellationToken);
    }
}
