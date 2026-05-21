using ERPSystem.Domain.Common;
using System.Collections.Generic;

namespace ERPSystem.Domain.HR.Entities;

public class Position : AuditableEntity
{
    public string Code { get; set; } = string.Empty;
    public string TitleAr { get; set; } = string.Empty;
    public string? TitleEn { get; set; }

    // Optional relation to department
    public int? DepartmentId { get; set; }
    public Department? Department { get; set; }

    // Employees in this position
    public ICollection<Employee> Employees { get; set; } = new List<Employee>();
}
