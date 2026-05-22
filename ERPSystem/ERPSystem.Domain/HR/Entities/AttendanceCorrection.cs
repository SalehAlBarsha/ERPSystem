using ERPSystem.Domain.Common;
using ERPSystem.Domain.HR.Enums;
using System;

namespace ERPSystem.Domain.HR.Entities;

public class AttendanceCorrection : AuditableEntity
{
    public int EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;

    public DateTime Date { get; set; }
    public string ShiftType { get; set; } = "Period1"; // Period1, Period2
    public string PunchType { get; set; } = "CheckIn"; // CheckIn, CheckOut
    public TimeSpan CorrectTime { get; set; }
    public string Reason { get; set; } = string.Empty;
    public LeaveStatus Status { get; set; } = LeaveStatus.Pending; // Pending, Approved, Rejected
    public string? Notes { get; set; }
    public int? ApprovedById { get; set; }
    public DateTime? ApprovedAt { get; set; }
}
