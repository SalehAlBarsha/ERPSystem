using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.HR.Entities;
using ERPSystem.Domain.HR.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.HR.Leaves.Commands;

public class CreateLeaveRequestCommand : IRequest<int>
{
    public int EmployeeId { get; set; }
    public LeaveType LeaveType { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string? Notes { get; set; }
}

public class CreateLeaveRequestCommandHandler : IRequestHandler<CreateLeaveRequestCommand, int>
{
    private readonly IERPDbContext _context;

    public CreateLeaveRequestCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<int> Handle(CreateLeaveRequestCommand request, CancellationToken cancellationToken)
    {
        // Validation: EndDate should be >= StartDate
        if (request.EndDate.Date < request.StartDate.Date)
        {
            throw new InvalidOperationException("تاريخ الانتهاء لا يمكن أن يكون قبل تاريخ البدء.");
        }

        // Validation: Check leave allocation balance for paid leave types
        if (request.LeaveType != LeaveType.Unpaid)
        {
            var year = request.StartDate.Year;
            var allocation = await _context.LeaveAllocations
                .FirstOrDefaultAsync(a => a.EmployeeId == request.EmployeeId &&
                                          a.LeaveType == request.LeaveType &&
                                          a.Year == year, cancellationToken);

            if (allocation == null)
            {
                throw new InvalidOperationException("لا يوجد رصيد إجازات مخصص لهذا الموظف لهذا العام ونوع الإجازة المختار.");
            }

            var requestedDays = (request.EndDate.Date - request.StartDate.Date).Days + 1;
            var remainingDays = allocation.AllocatedDays - allocation.UsedDays;

            // Fetch pending requests of the same type in the same year to account for consumed balance
            var pendingRequests = await _context.LeaveRequests
                .Where(l => l.EmployeeId == request.EmployeeId &&
                            l.LeaveType == request.LeaveType &&
                            l.Status == LeaveStatus.Pending &&
                            l.StartDate.Year == year)
                .ToListAsync(cancellationToken);

            var pendingDays = 0;
            foreach (var pr in pendingRequests)
            {
                pendingDays += (pr.EndDate.Date - pr.StartDate.Date).Days + 1;
            }

            if (remainingDays - pendingDays < requestedDays)
            {
                throw new InvalidOperationException($"رصيد الإجازات المتبقي غير كافٍ. المتبقي: {remainingDays - pendingDays} يوم (مع مراعاة الطلبات المعلقة)، المطلوبة: {requestedDays} يوم.");
            }
        }

        // Validation: Check for overlapping approved/pending leaves
        var overlaps = await _context.LeaveRequests
            .AnyAsync(l => l.EmployeeId == request.EmployeeId &&
                           l.Status != LeaveStatus.Rejected &&
                           ((request.StartDate.Date >= l.StartDate.Date && request.StartDate.Date <= l.EndDate.Date) ||
                            (request.EndDate.Date >= l.StartDate.Date && request.EndDate.Date <= l.EndDate.Date) ||
                            (request.StartDate.Date <= l.StartDate.Date && request.EndDate.Date >= l.EndDate.Date)),
                           cancellationToken);

        if (overlaps)
        {
            throw new InvalidOperationException("يوجد طلب إجازة آخر متداخل مع هذه الفترة للموظف المحدد.");
        }

        var leave = new LeaveRequest
        {
            EmployeeId = request.EmployeeId,
            LeaveType = request.LeaveType,
            StartDate = request.StartDate.Date,
            EndDate = request.EndDate.Date,
            Reason = request.Reason,
            Notes = request.Notes,
            Status = LeaveStatus.Pending,
            CreatedAt = DateTime.UtcNow
        };

        _context.LeaveRequests.Add(leave);
        await _context.SaveChangesAsync(cancellationToken);

        return leave.Id;
    }
}
