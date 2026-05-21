using ERPSystem.Domain.Common;
using ERPSystem.Domain.HR.Enums;
using System;

namespace ERPSystem.Domain.HR.Entities;

public class AttendanceRecord : AuditableEntity
{
    public int EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;

    public DateTime Date { get; set; }
    public AttendanceStatus Status { get; set; } = AttendanceStatus.Present;

    public DateTime? CheckInTime { get; set; }
    public DateTime? CheckOutTime { get; set; }

    // Geolocation details for mobile integration
    public double? CheckInLatitude { get; set; }
    public double? CheckInLongitude { get; set; }
    public double? CheckOutLatitude { get; set; }
    public double? CheckOutLongitude { get; set; }

    // Device identifier details
    public string? CheckInDevice { get; set; }
    public string? CheckOutDevice { get; set; }

    public string? Notes { get; set; }
}
