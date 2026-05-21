using ERPSystem.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.HR.Positions.Commands;

public class DeletePositionCommand : IRequest<bool>
{
    public int Id { get; set; }
}

public class DeletePositionCommandHandler : IRequestHandler<DeletePositionCommand, bool>
{
    private readonly IERPDbContext _context;

    public DeletePositionCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(DeletePositionCommand request, CancellationToken cancellationToken)
    {
        var position = await _context.Positions.FindAsync(new object[] { request.Id }, cancellationToken);
        if (position == null)
            return false;

        var hasEmployees = await _context.Employees.AnyAsync(e => e.PositionId == request.Id, cancellationToken);
        if (hasEmployees)
        {
            throw new InvalidOperationException("لا يمكن حذف وظيفة مرتبطة بموظفين حاليين.");
        }

        _context.Positions.Remove(position);
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
