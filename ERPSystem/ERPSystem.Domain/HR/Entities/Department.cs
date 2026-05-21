using ERPSystem.Domain.Common;
using System;
using System.Collections.Generic;

namespace ERPSystem.Domain.HR.Entities;

public class Department : AuditableEntity
{
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string? NameEn { get; set; }

    // Tree hierarchy
    public int? ParentDepartmentId { get; set; }
    public Department? ParentDepartment { get; set; }
    public ICollection<Department> ChildDepartments { get; set; } = new List<Department>();

    // Department Manager
    public int? ManagerId { get; set; }
    public Employee? Manager { get; set; }

    // Employees belonging to this department
    public ICollection<Employee> Employees { get; set; } = new List<Employee>();
}
