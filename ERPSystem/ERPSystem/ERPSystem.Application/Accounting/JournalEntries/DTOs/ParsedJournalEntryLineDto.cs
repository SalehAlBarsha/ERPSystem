using ERPSystem.Application.Common.Excel;

namespace ERPSystem.Application.Accounting.JournalEntries.DTOs;

public class ParsedJournalEntryLineDto : ParsedDtoBase
{
    public string GroupKey { get; set; } = string.Empty;
    public DateTime? EntryDate { get; set; }
    public string EntryDescription { get; set; } = string.Empty;
    public string? Reference { get; set; }
    public string? CurrencyCode { get; set; }
    public decimal? ExchangeRate { get; set; }

    public string AccountCode { get; set; } = string.Empty;
    public string? AccountNameAr { get; set; }
    public decimal DebitAmount { get; set; }
    public decimal CreditAmount { get; set; }
    public string? LineDescription { get; set; }

    public string? CostCenterCode { get; set; }
    public string? CostCenterNameAr { get; set; }
    public string? CustomerCode { get; set; }
    public string? CustomerNameAr { get; set; }
    public string? VendorCode { get; set; }
    public string? VendorNameAr { get; set; }
}
