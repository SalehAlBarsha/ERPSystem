using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.HR.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.HR.Employees.Commands;

public class CreateEmployeeCommand : IRequest<int>
{
    public string EmployeeNumber { get; set; } = string.Empty;
    public string FirstNameAr { get; set; } = string.Empty;
    public string LastNameAr { get; set; } = string.Empty;
    public string? FirstNameEn { get; set; }
    public string? LastNameEn { get; set; }
    public int? DepartmentId { get; set; }
    public int? PositionId { get; set; }
    public DateTime HireDate { get; set; }
    public bool IsActive { get; set; } = true;
    public int? UserId { get; set; }
}

public class CreateEmployeeCommandHandler : IRequestHandler<CreateEmployeeCommand, int>
{
    private readonly IERPDbContext _context;

    public CreateEmployeeCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<int> Handle(CreateEmployeeCommand request, CancellationToken cancellationToken)
    {
        // Validate unique employee number
        var exists = await _context.Employees.AnyAsync(e => e.EmployeeNumber == request.EmployeeNumber, cancellationToken);
        if (exists)
        {
            throw new InvalidOperationException("رقم الموظف مكرر وموجود مسبقاً.");
        }

        // Validate that UserId isn't already assigned to another employee
        if (request.UserId.HasValue)
        {
            var userAssigned = await _context.Employees.AnyAsync(e => e.UserId == request.UserId, cancellationToken);
            if (userAssigned)
            {
                throw new InvalidOperationException("مستخدم النظام هذا مرتبط بالفعل بموظف آخر.");
            }
        }

        var employee = new Employee
        {
            EmployeeNumber = request.EmployeeNumber,
            FirstNameAr = request.FirstNameAr,
            LastNameAr = request.LastNameAr,
            FirstNameEn = request.FirstNameEn,
            LastNameEn = request.LastNameEn,
            DepartmentId = request.DepartmentId,
            PositionId = request.PositionId,
            HireDate = request.HireDate,
            IsActive = request.IsActive,
            UserId = request.UserId,
            CreatedAt = DateTime.UtcNow
        };

        _context.Employees.Add(employee);
        await _context.SaveChangesAsync(cancellationToken);

        return employee.Id;
    }
}
