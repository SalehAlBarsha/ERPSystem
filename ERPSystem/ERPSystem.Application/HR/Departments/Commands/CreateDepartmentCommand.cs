using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.HR.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.HR.Departments.Commands;

public class CreateDepartmentCommand : IRequest<int>
{
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string? NameEn { get; set; }
    public int? ParentDepartmentId { get; set; }
    public int? ManagerId { get; set; }
}

public class CreateDepartmentCommandHandler : IRequestHandler<CreateDepartmentCommand, int>
{
    private readonly IERPDbContext _context;

    public CreateDepartmentCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<int> Handle(CreateDepartmentCommand request, CancellationToken cancellationToken)
    {
        var exists = await _context.Departments.AnyAsync(d => d.Code == request.Code, cancellationToken);
        if (exists)
        {
            throw new InvalidOperationException("رمز القسم مكرر وموجود مسبقاً.");
        }

        var department = new Department
        {
            Code = request.Code,
            NameAr = request.NameAr,
            NameEn = request.NameEn,
            ParentDepartmentId = request.ParentDepartmentId,
            ManagerId = request.ManagerId,
            CreatedAt = DateTime.UtcNow
        };

        _context.Departments.Add(department);
        await _context.SaveChangesAsync(cancellationToken);

        return department.Id;
    }
}
