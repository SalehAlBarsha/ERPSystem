using ERPSystem.Application.Common.Interfaces;
using MediatR;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.HR.Employees.Commands;

public class UpdateEmployeeContractCommand : IRequest<bool>
{
    public int EmployeeId { get; set; }
    public string? ContractNumber { get; set; }
    public DateTime? ContractStartDate { get; set; }
    public DateTime? ContractEndDate { get; set; }
    public string? ContractType { get; set; }
}

public class UpdateEmployeeContractCommandHandler : IRequestHandler<UpdateEmployeeContractCommand, bool>
{
    private readonly IERPDbContext _context;

    public UpdateEmployeeContractCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(UpdateEmployeeContractCommand request, CancellationToken cancellationToken)
    {
        var employee = await _context.Employees.FindAsync(new object[] { request.EmployeeId }, cancellationToken);
        if (employee == null)
            return false;

        employee.ContractNumber = request.ContractNumber;
        employee.ContractStartDate = request.ContractStartDate;
        employee.ContractEndDate = request.ContractEndDate;
        employee.ContractType = request.ContractType;
        employee.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
