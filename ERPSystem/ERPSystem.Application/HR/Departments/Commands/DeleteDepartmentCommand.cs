using ERPSystem.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.HR.Departments.Commands;

public class DeleteDepartmentCommand : IRequest<bool>
{
    public int Id { get; set; }
}

public class DeleteDepartmentCommandHandler : IRequestHandler<DeleteDepartmentCommand, bool>
{
    private readonly IERPDbContext _context;

    public DeleteDepartmentCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(DeleteDepartmentCommand request, CancellationToken cancellationToken)
    {
        var department = await _context.Departments.FindAsync(new object[] { request.Id }, cancellationToken);
        if (department == null)
            return false;

        var hasChildren = await _context.Departments.AnyAsync(d => d.ParentDepartmentId == request.Id, cancellationToken);
        if (hasChildren)
        {
            throw new InvalidOperationException("لا يمكن حذف قسم يحتوي على أقسام فرعية.");
        }

        var hasEmployees = await _context.Employees.AnyAsync(e => e.DepartmentId == request.Id, cancellationToken);
        if (hasEmployees)
        {
            throw new InvalidOperationException("لا يمكن حذف قسم مرتبط بموظفين حاليين.");
        }

        var hasPositions = await _context.Positions.AnyAsync(p => p.DepartmentId == request.Id, cancellationToken);
        if (hasPositions)
        {
            throw new InvalidOperationException("لا يمكن حذف قسم مرتبط بمسميات وظيفية.");
        }

        _context.Departments.Remove(department);
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
