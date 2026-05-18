using ERPSystem.Domain.Accounting.Enums;

namespace ERPSystem.Application.Accounting.Vouchers.DTOs;

public class VoucherDto
{
    public int Id { get; set; }
    public string VoucherNumber { get; set; } = string.Empty;
    public VoucherType VoucherType { get; set; }
    public DateTime VoucherDate { get; set; }
    public decimal Amount { get; set; }
    public int AccountId { get; set; }
    public string AccountCode { get; set; } = string.Empty;
    public string AccountNameAr { get; set; } = string.Empty;
    public int RelatedAccountId { get; set; }
    public string RelatedAccountCode { get; set; } = string.Empty;
    public string RelatedAccountNameAr { get; set; } = string.Empty;
    public int? CostCenterId { get; set; }
    public string? CostCenterName { get; set; }
    public string Description { get; set; } = string.Empty;
    public string Reference { get; set; } = string.Empty;
    public int? JournalEntryId { get; set; }
    public string? JournalEntryNumber { get; set; }
}
