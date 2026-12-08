using ERPSystem.Domain.Accounting.Enums;

namespace ERPSystem.Application.Accounting.JournalEntries.DTOs;

public class JournalEntryDto
{
    public int Id { get; set; }
    public string EntryNumber { get; set; } = string.Empty;
    public DateTime EntryDate { get; set; }
    public string Description { get; set; } = string.Empty;
    public string? Reference { get; set; }
    public JournalEntryStatus Status { get; set; }
    public decimal TotalDebit { get; set; }
    public decimal TotalCredit { get; set; }
    public bool IsDistributed { get; set; }
    public bool HasDependentTransactions { get; set; }
    public string? DependentTransactionDescription { get; set; }
    public int CurrencyId { get; set; }
    public string CurrencyName { get; set; } = string.Empty;
    public decimal ExchangeRate { get; set; }
    public int? ReversedFromEntryId { get; set; }
    public bool IsReversal { get; set; }
    public List<JournalEntryLineDto> Lines { get; set; } = new();
}

public class JournalEntryLineDto
{
    public int Id { get; set; }
    public int AccountId { get; set; }
    public string AccountCode { get; set; } = string.Empty;
    public string AccountNameAr { get; set; } = string.Empty;
    public decimal DebitAmount { get; set; }
    public decimal CreditAmount { get; set; }
    public string? Description { get; set; }
    public int LineOrder { get; set; }
    public int? CostCenterId { get; set; }
    public string? CostCenterName { get; set; }
    public int? CustomerId { get; set; }
    public string? CustomerName { get; set; }
    public int? VendorId { get; set; }
    public string? VendorName { get; set; }
}
