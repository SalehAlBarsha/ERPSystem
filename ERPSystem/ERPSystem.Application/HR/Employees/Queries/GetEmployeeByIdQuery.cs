using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.HR.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.HR.Employees.Queries;

public class GetEmployeeByIdQuery : IRequest<Employee?>
{
    public int Id { get; set; }
}

public class GetEmployeeByIdQueryHandler : IRequestHandler<GetEmployeeByIdQuery, Employee?>
{
    private readonly IERPDbContext _context;

    public GetEmployeeByIdQueryHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<Employee?> Handle(GetEmployeeByIdQuery request, CancellationToken cancellationToken)
    {
        return await _context.Employees
            .Include(e => e.User)
            .Include(e => e.Department)
            .Include(e => e.Position)
            .Include(e => e.CostCenter)
            .FirstOrDefaultAsync(e => e.Id == request.Id, cancellationToken);
    }
}
