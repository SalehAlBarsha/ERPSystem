using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.HR.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.HR.Leaves.Queries;

public class GetLeaveRequestsQuery : IRequest<List<LeaveRequest>>
{
    public int? EmployeeId { get; set; }
}

public class GetLeaveRequestsQueryHandler : IRequestHandler<GetLeaveRequestsQuery, List<LeaveRequest>>
{
    private readonly IERPDbContext _context;

    public GetLeaveRequestsQueryHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<List<LeaveRequest>> Handle(GetLeaveRequestsQuery request, CancellationToken cancellationToken)
    {
        var query = _context.LeaveRequests
            .AsNoTracking()
            .Include(x => x.Employee)
            .Include(x => x.ApprovedBy)
            .AsQueryable();

        if (request.EmployeeId.HasValue)
        {
            query = query.Where(x => x.EmployeeId == request.EmployeeId.Value);
        }

        return await query.ToListAsync(cancellationToken);
    }
}
