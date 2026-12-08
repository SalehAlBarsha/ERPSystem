using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.HR.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.HR.Employees.Queries;

public class GetEmployeesQuery : IRequest<List<Employee>>
{
}

public class GetEmployeesQueryHandler : IRequestHandler<GetEmployeesQuery, List<Employee>>
{
    private readonly IERPDbContext _context;

    public GetEmployeesQueryHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<List<Employee>> Handle(GetEmployeesQuery request, CancellationToken cancellationToken)
    {
        return await _context.Employees
            .AsNoTracking()
            .Include(e => e.User)
            .Include(e => e.Department)
            .Include(e => e.Position)
            .Include(e => e.CostCenter)
            .ToListAsync(cancellationToken);
    }
}
