using ERPSystem.Domain.Common;
using ERPSystem.Domain.HR.Enums;
using ERPSystem.Domain.Identity.Entities;
using System;

namespace ERPSystem.Domain.HR.Entities;

public class LeaveRequest : AuditableEntity
{
    public int EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;

    public LeaveType LeaveType { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public LeaveStatus Status { get; set; } = LeaveStatus.Pending;

    public string Reason { get; set; } = string.Empty;
    public string? Notes { get; set; }

    public int? ApprovedById { get; set; }
    public AppUser? ApprovedBy { get; set; }
    public DateTime? ApprovedAt { get; set; }
}
