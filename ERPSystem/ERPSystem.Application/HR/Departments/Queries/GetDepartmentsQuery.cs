using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.HR.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.HR.Departments.Queries;

public class GetDepartmentsQuery : IRequest<List<Department>>
{
}

public class GetDepartmentsQueryHandler : IRequestHandler<GetDepartmentsQuery, List<Department>>
{
    private readonly IERPDbContext _context;

    public GetDepartmentsQueryHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<List<Department>> Handle(GetDepartmentsQuery request, CancellationToken cancellationToken)
    {
        return await _context.Departments
            .Include(d => d.ParentDepartment)
            .Include(d => d.Manager)
            .ToListAsync(cancellationToken);
    }
}
