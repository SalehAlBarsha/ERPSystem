using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.HR.Entities;
using ERPSystem.Domain.HR.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.HR.LeaveAllocations.Commands;

public class CreateLeaveAllocationCommand : IRequest<int>
{
    public int EmployeeId { get; set; }
    public LeaveType LeaveType { get; set; }
    public int Year { get; set; }
    public int AllocatedDays { get; set; }
}

public class CreateLeaveAllocationCommandHandler : IRequestHandler<CreateLeaveAllocationCommand, int>
{
    private readonly IERPDbContext _context;

    public CreateLeaveAllocationCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<int> Handle(CreateLeaveAllocationCommand request, CancellationToken cancellationToken)
    {
        // Check if allocation already exists
        var existing = await _context.LeaveAllocations
            .AnyAsync(a => a.EmployeeId == request.EmployeeId &&
                           a.LeaveType == request.LeaveType &&
                           a.Year == request.Year, cancellationToken);

        if (existing)
        {
            throw new InvalidOperationException("يوجد رصيد مخصص مسبقاً لهذا الموظف لنفس نوع الإجازة والسنة.");
        }

        var allocation = new LeaveAllocation
        {
            EmployeeId = request.EmployeeId,
            LeaveType = request.LeaveType,
            Year = request.Year,
            AllocatedDays = request.AllocatedDays,
            UsedDays = 0,
            CreatedAt = DateTime.UtcNow
        };

        _context.LeaveAllocations.Add(allocation);
        await _context.SaveChangesAsync(cancellationToken);

        return allocation.Id;
    }
}
