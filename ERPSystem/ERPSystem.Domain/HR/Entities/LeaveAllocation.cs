using ERPSystem.Domain.Common;
using ERPSystem.Domain.HR.Enums;
using System;

namespace ERPSystem.Domain.HR.Entities;

public class LeaveAllocation : AuditableEntity
{
    public int EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;

    public LeaveType LeaveType { get; set; }
    public int Year { get; set; }
    public int AllocatedDays { get; set; } // الأيام المخصصة (مثلاً 30 يوماً للسنوية)
    public int UsedDays { get; set; } // الأيام المستهلكة فعلياً
}
