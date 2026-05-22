using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.HR.Entities;
using ERPSystem.Domain.HR.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.HR.Attendance.Queries;

public class GetAttendanceCorrectionsQuery : IRequest<List<AttendanceCorrection>>
{
    public int? EmployeeId { get; set; }
    public LeaveStatus? Status { get; set; }
    public DateTime? StartDate { get; set; }
    public DateTime? EndDate { get; set; }
}

public class GetAttendanceCorrectionsQueryHandler : IRequestHandler<GetAttendanceCorrectionsQuery, List<AttendanceCorrection>>
{
    private readonly IERPDbContext _context;

    public GetAttendanceCorrectionsQueryHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<List<AttendanceCorrection>> Handle(GetAttendanceCorrectionsQuery request, CancellationToken cancellationToken)
    {
        var query = _context.AttendanceCorrections
            .Include(c => c.Employee)
            .AsQueryable();

        if (request.EmployeeId.HasValue)
        {
            query = query.Where(c => c.EmployeeId == request.EmployeeId.Value);
        }

        if (request.Status.HasValue)
        {
            query = query.Where(c => c.Status == request.Status.Value);
        }

        if (request.StartDate.HasValue)
        {
            query = query.Where(c => c.Date >= request.StartDate.Value.Date);
        }

        if (request.EndDate.HasValue)
        {
            query = query.Where(c => c.Date <= request.EndDate.Value.Date);
        }

        return await query
            .OrderByDescending(c => c.Date)
            .ThenBy(c => c.CreatedAt)
            .ToListAsync(cancellationToken);
    }
}
