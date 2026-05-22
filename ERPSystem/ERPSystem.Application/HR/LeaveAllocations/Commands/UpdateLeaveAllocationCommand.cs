using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.HR.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.HR.LeaveAllocations.Commands;

public class UpdateLeaveAllocationCommand : IRequest<bool>
{
    public int Id { get; set; }
    public int AllocatedDays { get; set; }
    public int UsedDays { get; set; }
}

public class UpdateLeaveAllocationCommandHandler : IRequestHandler<UpdateLeaveAllocationCommand, bool>
{
    private readonly IERPDbContext _context;

    public UpdateLeaveAllocationCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(UpdateLeaveAllocationCommand request, CancellationToken cancellationToken)
    {
        var allocation = await _context.LeaveAllocations
            .FirstOrDefaultAsync(a => a.Id == request.Id, cancellationToken);

        if (allocation == null) return false;

        if (request.AllocatedDays < request.UsedDays)
        {
            throw new InvalidOperationException("لا يمكن أن يكون الرصيد المخصص أقل من الأيام المستهلكة.");
        }

        allocation.AllocatedDays = request.AllocatedDays;
        allocation.UsedDays = request.UsedDays;
        allocation.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
