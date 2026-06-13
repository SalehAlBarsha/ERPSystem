using System.Collections.Generic;
using ERPSystem.Application.Common.Excel;

namespace ERPSystem.Application.HR.Employees.DTOs;

public class ParsedEmployeeDto : ParsedDtoBase
{
    public string EmployeeNumber { get; set; } = string.Empty;
    public string FirstNameAr { get; set; } = string.Empty;
    public string LastNameAr { get; set; } = string.Empty;
    public string FirstNameEn { get; set; } = string.Empty;
    public string LastNameEn { get; set; } = string.Empty;
    public string? DepartmentName { get; set; }
    public string? PositionName { get; set; }
    public string? HireDateStr { get; set; }
    public string? BasicSalaryStr { get; set; }

    public string ExistingFirstNameAr { get; set; } = string.Empty;
    public string ExistingLastNameAr { get; set; } = string.Empty;
    public string ExistingFirstNameEn { get; set; } = string.Empty;
    public string ExistingLastNameEn { get; set; } = string.Empty;
    public string? ExistingDepartmentName { get; set; }
    public string? ExistingPositionName { get; set; }
    public string? ExistingHireDateStr { get; set; }
    public string? ExistingBasicSalaryStr { get; set; }
}
