using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.HR.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.HR.LeaveAllocations.Queries;

public class GetLeaveAllocationsQuery : IRequest<List<LeaveAllocation>>
{
    public int? EmployeeId { get; set; }
    public int? Year { get; set; }
}

public class GetLeaveAllocationsQueryHandler : IRequestHandler<GetLeaveAllocationsQuery, List<LeaveAllocation>>
{
    private readonly IERPDbContext _context;

    public GetLeaveAllocationsQueryHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<List<LeaveAllocation>> Handle(GetLeaveAllocationsQuery request, CancellationToken cancellationToken)
    {
        var query = _context.LeaveAllocations
            .Include(a => a.Employee)
            .AsQueryable();

        if (request.EmployeeId.HasValue)
        {
            query = query.Where(a => a.EmployeeId == request.EmployeeId.Value);
        }

        if (request.Year.HasValue)
        {
            query = query.Where(a => a.Year == request.Year.Value);
        }

        return await query
            .OrderBy(a => a.Employee.FirstNameAr)
            .ThenBy(a => a.LeaveType)
            .ToListAsync(cancellationToken);
    }
}
