using System.Collections.Generic;

namespace ERPSystem.Application.HR.Employees.DTOs;

public class ParsedEmployeeDto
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

    public bool IsValid { get; set; } = true;
    public List<string> ValidationErrors { get; set; } = new();
}
