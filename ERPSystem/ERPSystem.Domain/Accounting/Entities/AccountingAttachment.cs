using ERPSystem.Domain.Common;

namespace ERPSystem.Domain.Accounting.Entities;

public class AccountingAttachment : AuditableEntity
{
    public int? JournalEntryId { get; set; }
    public JournalEntry? JournalEntry { get; set; }

    public int? VoucherId { get; set; }
    public Voucher? Voucher { get; set; }

    public string FileName { get; set; } = string.Empty;
    public string StoredFileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public string? Notes { get; set; }
    public string? UploadedBy { get; set; }
}
