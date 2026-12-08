using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.HR.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.HR.Attendance.Queries;

public class GetAttendanceRecordsQuery : IRequest<List<AttendanceRecord>>
{
    public int? EmployeeId { get; set; }
    public DateTime? StartDate { get; set; }
    public DateTime? EndDate { get; set; }
}

public class GetAttendanceRecordsQueryHandler : IRequestHandler<GetAttendanceRecordsQuery, List<AttendanceRecord>>
{
    private readonly IERPDbContext _context;

    public GetAttendanceRecordsQueryHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<List<AttendanceRecord>> Handle(GetAttendanceRecordsQuery request, CancellationToken cancellationToken)
    {
        var query = _context.AttendanceRecords
            .AsNoTracking()
            .Include(a => a.Employee)
            .AsQueryable();

        if (request.EmployeeId.HasValue)
        {
            query = query.Where(a => a.EmployeeId == request.EmployeeId.Value);
        }

        if (request.StartDate.HasValue)
        {
            query = query.Where(a => a.Date >= request.StartDate.Value.Date);
        }

        if (request.EndDate.HasValue)
        {
            query = query.Where(a => a.Date <= request.EndDate.Value.Date);
        }

        return await query.OrderBy(a => a.Date).ThenBy(a => a.EmployeeId).ToListAsync(cancellationToken);
    }
}
