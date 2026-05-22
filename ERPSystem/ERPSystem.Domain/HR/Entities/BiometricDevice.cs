using ERPSystem.Domain.Common;
using System;

namespace ERPSystem.Domain.HR.Entities;

public class BiometricDevice : AuditableEntity
{
    public string DeviceName { get; set; } = string.Empty;
    public string IpAddress { get; set; } = string.Empty;
    public int Port { get; set; } = 4370;
    public string? SerialNumber { get; set; }
    public bool IsOnline { get; set; }
    public DateTime? LastSyncTime { get; set; }
    public string Location { get; set; } = string.Empty;
}
