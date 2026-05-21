using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.HR.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.HR.Departments.Queries;

public class GetDepartmentByIdQuery : IRequest<Department?>
{
    public int Id { get; set; }
}

public class GetDepartmentByIdQueryHandler : IRequestHandler<GetDepartmentByIdQuery, Department?>
{
    private readonly IERPDbContext _context;

    public GetDepartmentByIdQueryHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<Department?> Handle(GetDepartmentByIdQuery request, CancellationToken cancellationToken)
    {
        return await _context.Departments
            .Include(d => d.ParentDepartment)
            .Include(d => d.Manager)
            .Include(d => d.ChildDepartments)
            .Include(d => d.Employees)
            .FirstOrDefaultAsync(d => d.Id == request.Id, cancellationToken);
    }
}
