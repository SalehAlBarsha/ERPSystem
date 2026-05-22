using ERPSystem.Domain.Common;
using System;

namespace ERPSystem.Domain.HR.Entities;

public class EmployeeDocument : AuditableEntity
{
    public int EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;

    public string DocumentType { get; set; } = string.Empty; // جواز سفر، بطاقة هوية، إقامة، رخصة قيادة، إلخ
    public string DocumentNumber { get; set; } = string.Empty;
    public DateTime IssueDate { get; set; }
    public DateTime ExpiryDate { get; set; }
    public string? IssuingAuthority { get; set; } // جهة الإصدار
    public string? AttachmentPath { get; set; } // مسار الملف المرفق
}
