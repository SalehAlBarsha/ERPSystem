using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.HR.Employees.DTOs;
using ERPSystem.Application.Common.Excel;
using ERPSystem.Domain.HR.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.HR.Employees.Commands;

public class ImportEmployeesBulkCommand : IRequest<ExcelImportResult>
{
    public List<ParsedEmployeeDto> Employees { get; set; } = new();
    public string FileName { get; set; } = string.Empty;
    public string ImportedBy { get; set; } = string.Empty;
    public Func<int, int, string, Task>? OnProgress { get; set; }
}

public class ImportEmployeesBulkCommandHandler : IRequestHandler<ImportEmployeesBulkCommand, ExcelImportResult>
{
    private readonly EmployeesExcelImportService _importService;

    public ImportEmployeesBulkCommandHandler(EmployeesExcelImportService importService)
    {
        _importService = importService;
    }

    public async Task<ExcelImportResult> Handle(ImportEmployeesBulkCommand request, CancellationToken cancellationToken)
    {
        return await _importService.ImportAsync(
            request.Employees,
            request.FileName,
            request.ImportedBy,
            request.OnProgress,
            cancellationToken);
    }
}

public class EmployeesExcelImportService : ExcelImportServiceBase<ParsedEmployeeDto>
{
    private Dictionary<string, Employee> _existingEmployees = new();
    private Dictionary<string, int> _departments = new();
    private Dictionary<string, int> _positions = new();

    protected override string ModuleName => "Employees";

    public EmployeesExcelImportService(IERPDbContext context, ILogger<EmployeesExcelImportService> logger) 
        : base(context, logger)
    {
    }

    protected override async Task PreImportSetupAsync(List<ParsedEmployeeDto> validItems, CancellationToken cancellationToken)
    {
        var empNumbers = validItems.Select(e => e.EmployeeNumber.Trim()).ToList();
        _existingEmployees = await _context.Employees
            .Where(e => empNumbers.Contains(e.EmployeeNumber))
            .ToDictionaryAsync(e => e.EmployeeNumber.Trim().ToLower(), e => e, cancellationToken);

        _departments = await _context.Departments
            .ToDictionaryAsync(d => d.NameAr.Trim().ToLower(), d => d.Id, cancellationToken);

        _positions = await _context.Positions
            .ToDictionaryAsync(p => p.TitleAr.Trim().ToLower(), p => p.Id, cancellationToken);
    }

    protected override async Task<bool?> ProcessItemAsync(ParsedEmployeeDto empDto, CancellationToken cancellationToken)
    {
        int? deptId = null;
        if (!string.IsNullOrEmpty(empDto.DepartmentName) && _departments.TryGetValue(empDto.DepartmentName.Trim().ToLower(), out var dId))
        {
            deptId = dId;
        }

        int? posId = null;
        if (!string.IsNullOrEmpty(empDto.PositionName) && _positions.TryGetValue(empDto.PositionName.Trim().ToLower(), out var pId))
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

        var key = empDto.EmployeeNumber.Trim().ToLower();
        if (_existingEmployees.TryGetValue(key, out var existingEmp))
        {
            existingEmp.FirstNameAr = empDto.FirstNameAr.Trim();
            existingEmp.LastNameAr = empDto.LastNameAr.Trim();
            existingEmp.FirstNameEn = empDto.FirstNameEn.Trim();
            existingEmp.LastNameEn = empDto.LastNameEn.Trim();
            existingEmp.DepartmentId = deptId;
            existingEmp.PositionId = posId;
            existingEmp.HireDate = hireDate;
            existingEmp.BasicSalary = basicSalary;
            existingEmp.UpdatedAt = DateTime.UtcNow;

            _context.Employees.Update(existingEmp);
            return true;
        }
        else
        {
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
            _existingEmployees.Add(key, newEmployee);
            return false;
        }
    }

    protected override string GetItemDisplayKey(ParsedEmployeeDto dto) => dto.EmployeeNumber;
}
