using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.HR.Employees.DTOs;
using ERPSystem.Domain.HR.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.HR.Employees.Commands;

public class ImportEmployeesBulkCommand : IRequest<ImportEmployeesResult>
{
    public List<ParsedEmployeeDto> Employees { get; set; } = new();
}

public class ImportEmployeesBulkCommandHandler : IRequestHandler<ImportEmployeesBulkCommand, ImportEmployeesResult>
{
    private readonly IERPDbContext _context;

    public ImportEmployeesBulkCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<ImportEmployeesResult> Handle(ImportEmployeesBulkCommand request, CancellationToken cancellationToken)
    {
        var result = new ImportEmployeesResult { Success = true };
        var validEmployees = request.ItemsToImport(request.Employees);

        if (!validEmployees.Any())
        {
            result.Success = false;
            result.Errors.Add("لا توجد سجلات موظفين صالحة للاستيراد.");
            return result;
        }

        try
        {
            // Prefetch lookups
            var departments = await _context.Departments.ToDictionaryAsync(d => d.NameAr.Trim().ToLower(), d => d.Id, cancellationToken);
            var positions = await _context.Positions.ToDictionaryAsync(p => p.TitleAr.Trim().ToLower(), p => p.Id, cancellationToken);

            foreach (var empDto in validEmployees)
            {
                try
                {
                    int? deptId = null;
                    if (!string.IsNullOrEmpty(empDto.DepartmentName) && departments.TryGetValue(empDto.DepartmentName.Trim().ToLower(), out var dId))
                    {
                        deptId = dId;
                    }

                    int? posId = null;
                    if (!string.IsNullOrEmpty(empDto.PositionName) && positions.TryGetValue(empDto.PositionName.Trim().ToLower(), out var pId))
                    {
                        posId = pId;
                    }

                    DateTime hireDate = DateTime.Today;
                    if (DateTime.TryParse(empDto.HireDateStr, out DateTime parsedDate))
                    {
                        hireDate = parsedDate;
                    }

                    decimal basicSalary = 0;
                    if (decimal.TryParse(empDto.BasicSalaryStr, out decimal parsedSalary))
                    {
                        basicSalary = parsedSalary;
                    }

                    var newEmployee = new Employee
                    {
                        EmployeeNumber = empDto.EmployeeNumber.Trim(),
                        FirstNameAr = empDto.FirstNameAr.Trim(),
                        LastNameAr = empDto.LastNameAr.Trim(),
                        FirstNameEn = empDto.FirstNameEn.Trim(),
                        LastNameEn = empDto.LastNameEn.Trim(),
                        DepartmentId = deptId,
                        PositionId = posId,
                        HireDate = hireDate,
                        BasicSalary = basicSalary,
                        IsActive = true,
                        CreatedAt = DateTime.UtcNow
                    };

                    _context.Employees.Add(newEmployee);
                    result.ImportedCount++;
                }
                catch (Exception ex)
                {
                    result.Errors.Add($"خطأ عند إدخال الموظف {empDto.EmployeeNumber}: {ex.Message}");
                }
            }

            if (result.ImportedCount > 0)
            {
                await _context.SaveChangesAsync(cancellationToken);
            }
        }
        catch (Exception ex)
        {
            result.Success = false;
            result.Errors.Add($"حدث خطأ أثناء حفظ الموظفين: {ex.Message}");
        }

        return result;
    }
}

public static class ImportEmployeesExtensions
{
    public static List<ParsedEmployeeDto> ItemsToImport(this ImportEmployeesBulkCommand cmd, List<ParsedEmployeeDto> list)
    {
        return list.Where(e => e.IsValid).ToList();
    }
}
