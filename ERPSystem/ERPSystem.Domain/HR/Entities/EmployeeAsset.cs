using ERPSystem.Domain.Common;
using System;

namespace ERPSystem.Domain.HR.Entities;

public class EmployeeAsset : AuditableEntity
{
    public int EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;

    public string AssetName { get; set; } = string.Empty; // لابتوب، سيارة، هاتف، إلخ
    public string? SerialNumber { get; set; }
    public DateTime HandoverDate { get; set; }
    public DateTime? ReturnDate { get; set; }
    public string Status { get; set; } = "Active"; // Active, Returned, Damaged
    public string? Notes { get; set; }
}
