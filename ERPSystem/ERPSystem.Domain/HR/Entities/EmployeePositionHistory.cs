using ERPSystem.Domain.Common;
using System;

namespace ERPSystem.Domain.HR.Entities;

public class EmployeePositionHistory : AuditableEntity
{
    public int EmployeeId { get; set; }
    public Employee? Employee { get; set; }

    public int? OldPositionId { get; set; }
    public Position? OldPosition { get; set; }

    public int? NewPositionId { get; set; }
    public Position? NewPosition { get; set; }

    public int? OldDepartmentId { get; set; }
    public Department? OldDepartment { get; set; }

    public int? NewDepartmentId { get; set; }
    public Department? NewDepartment { get; set; }

    public DateTime ChangeDate { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string? Notes { get; set; }
}
