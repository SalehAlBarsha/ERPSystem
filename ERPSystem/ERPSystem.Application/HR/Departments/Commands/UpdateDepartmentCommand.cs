using ERPSystem.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.HR.Departments.Commands;

public class UpdateDepartmentCommand : IRequest<bool>
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string? NameEn { get; set; }
    public int? ParentDepartmentId { get; set; }
    public int? ManagerId { get; set; }
}

public class UpdateDepartmentCommandHandler : IRequestHandler<UpdateDepartmentCommand, bool>
{
    private readonly IERPDbContext _context;

    public UpdateDepartmentCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(UpdateDepartmentCommand request, CancellationToken cancellationToken)
    {
        if (request.ParentDepartmentId.HasValue && request.ParentDepartmentId.Value == request.Id)
        {
            throw new InvalidOperationException("لا يمكن للقسم أن يكون قسماً فرعياً من نفسه.");
        }

        var department = await _context.Departments.FindAsync(new object[] { request.Id }, cancellationToken);
        if (department == null)
            return false;

        var exists = await _context.Departments.AnyAsync(d => d.Code == request.Code && d.Id != request.Id, cancellationToken);
        if (exists)
        {
            throw new InvalidOperationException("رمز القسم مكرر وموجود مسبقاً.");
        }

        department.Code = request.Code;
        department.NameAr = request.NameAr;
        department.NameEn = request.NameEn;
        department.ParentDepartmentId = request.ParentDepartmentId;
        department.ManagerId = request.ManagerId;
        department.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
