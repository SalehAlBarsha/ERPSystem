using ERPSystem.Domain.Common;
using System;

namespace ERPSystem.Domain.HR.Entities;

public class AttendancePolicy : AuditableEntity
{
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;

    public TimeSpan StartTime1 { get; set; }
    public TimeSpan EndTime1 { get; set; }

    public TimeSpan? StartTime2 { get; set; }
    public TimeSpan? EndTime2 { get; set; }

    public int LateGracePeriodMinutes { get; set; } = 0;
    public int EarlyLeaveGracePeriodMinutes { get; set; } = 0;

    public bool IsActive { get; set; } = true;
}
