using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.HR.Entities;
using MediatR;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.HR.Employees.Commands;

public class ChangeEmployeePositionCommand : IRequest<bool>
{
    public int EmployeeId { get; set; }
    public int? NewPositionId { get; set; }
    public int? NewDepartmentId { get; set; }
    public DateTime? ChangeDate { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string? Notes { get; set; }
}

public class ChangeEmployeePositionCommandHandler : IRequestHandler<ChangeEmployeePositionCommand, bool>
{
    private readonly IERPDbContext _context;

    public ChangeEmployeePositionCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(ChangeEmployeePositionCommand request, CancellationToken cancellationToken)
    {
        var employee = await _context.Employees.FindAsync(new object[] { request.EmployeeId }, cancellationToken);
        if (employee == null)
            return false;

        // Log history
        var history = new EmployeePositionHistory
        {
            EmployeeId = request.EmployeeId,
            OldPositionId = employee.PositionId,
            OldDepartmentId = employee.DepartmentId,
            NewPositionId = request.NewPositionId,
            NewDepartmentId = request.NewDepartmentId,
            ChangeDate = request.ChangeDate ?? DateTime.UtcNow,
            Reason = request.Reason,
            Notes = request.Notes,
            CreatedAt = DateTime.UtcNow
        };

        _context.EmployeePositionHistories.Add(history);

        // Update employee
        employee.PositionId = request.NewPositionId;
        employee.DepartmentId = request.NewDepartmentId;
        employee.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
