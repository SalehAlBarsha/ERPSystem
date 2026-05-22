using ERPSystem.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.HR.LeaveAllocations.Commands;

public class DeleteLeaveAllocationCommand : IRequest<bool>
{
    public int Id { get; set; }
}

public class DeleteLeaveAllocationCommandHandler : IRequestHandler<DeleteLeaveAllocationCommand, bool>
{
    private readonly IERPDbContext _context;

    public DeleteLeaveAllocationCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(DeleteLeaveAllocationCommand request, CancellationToken cancellationToken)
    {
        var allocation = await _context.LeaveAllocations
            .FirstOrDefaultAsync(a => a.Id == request.Id, cancellationToken);

        if (allocation == null) return false;

        if (allocation.UsedDays > 0)
        {
            throw new InvalidOperationException("لا يمكن حذف الرصيد المخصص لأن الموظف استهلك جزءاً منه بالفعل.");
        }

        _context.LeaveAllocations.Remove(allocation);
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
