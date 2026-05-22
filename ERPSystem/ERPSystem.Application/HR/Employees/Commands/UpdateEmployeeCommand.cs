using ERPSystem.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.HR.Employees.Commands;

public class UpdateEmployeeCommand : IRequest<bool>
{
    public int Id { get; set; }
    public string EmployeeNumber { get; set; } = string.Empty;
    public string FirstNameAr { get; set; } = string.Empty;
    public string LastNameAr { get; set; } = string.Empty;
    public string? FirstNameEn { get; set; }
    public string? LastNameEn { get; set; }
    public int? DepartmentId { get; set; }
    public int? PositionId { get; set; }
    public int? CostCenterId { get; set; }
    public DateTime HireDate { get; set; }
    public bool IsActive { get; set; }
    public int? UserId { get; set; }
    public int? AttendancePolicyId { get; set; }
    public string? ContractNumber { get; set; }
    public DateTime? ContractStartDate { get; set; }
    public DateTime? ContractEndDate { get; set; }
    public string? ContractType { get; set; }

    public decimal BasicSalary { get; set; }
    public decimal HousingAllowance { get; set; }
    public decimal TransportationAllowance { get; set; }
    public decimal OtherAllowances { get; set; }

    public string? BankName { get; set; }
    public string? BankAccountNumber { get; set; }
    public string? IBAN { get; set; }
}

public class UpdateEmployeeCommandHandler : IRequestHandler<UpdateEmployeeCommand, bool>
{
    private readonly IERPDbContext _context;

    public UpdateEmployeeCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(UpdateEmployeeCommand request, CancellationToken cancellationToken)
    {
        var employee = await _context.Employees.FindAsync(new object[] { request.Id }, cancellationToken);
        if (employee == null)
            return false;

        // Validate unique employee number
        var exists = await _context.Employees.AnyAsync(e => e.EmployeeNumber == request.EmployeeNumber && e.Id != request.Id, cancellationToken);
        if (exists)
        {
            throw new InvalidOperationException("رقم الموظف مكرر وموجود مسبقاً.");
        }

        // Validate that UserId isn't already assigned to another employee
        if (request.UserId.HasValue)
        {
            var userAssigned = await _context.Employees.AnyAsync(e => e.UserId == request.UserId && e.Id != request.Id, cancellationToken);
            if (userAssigned)
            {
                throw new InvalidOperationException("مستخدم النظام هذا مرتبط بالفعل بموظف آخر.");
            }
        }

        employee.EmployeeNumber = request.EmployeeNumber;
        employee.FirstNameAr = request.FirstNameAr;
        employee.LastNameAr = request.LastNameAr;
        employee.FirstNameEn = request.FirstNameEn;
        employee.LastNameEn = request.LastNameEn;
        employee.DepartmentId = request.DepartmentId;
        employee.PositionId = request.PositionId;
        employee.CostCenterId = request.CostCenterId;
        employee.HireDate = request.HireDate;
        employee.IsActive = request.IsActive;
        employee.UserId = request.UserId;
        employee.AttendancePolicyId = request.AttendancePolicyId;
        employee.ContractNumber = request.ContractNumber;
        employee.ContractStartDate = request.ContractStartDate;
        employee.ContractEndDate = request.ContractEndDate;
        employee.ContractType = request.ContractType;
        employee.BasicSalary = request.BasicSalary;
        employee.HousingAllowance = request.HousingAllowance;
        employee.TransportationAllowance = request.TransportationAllowance;
        employee.OtherAllowances = request.OtherAllowances;
        employee.BankName = request.BankName;
        employee.BankAccountNumber = request.BankAccountNumber;
        employee.IBAN = request.IBAN;
        employee.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
