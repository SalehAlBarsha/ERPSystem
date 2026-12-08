using ERPSystem.Domain.Accounting.Enums;

namespace ERPSystem.Application.Accounting.Vouchers.DTOs;

public class VoucherLineDto
{
    public int Id { get; set; }
    public int AccountId { get; set; }
    public string AccountCode { get; set; } = string.Empty;
    public string AccountNameAr { get; set; } = string.Empty;
    public int? CustomerId { get; set; }
    public string? CustomerName { get; set; }
    public int? VendorId { get; set; }
    public string? VendorName { get; set; }
    public int? CostCenterId { get; set; }
    public string? CostCenterName { get; set; }
    public decimal Amount { get; set; }
    public string Description { get; set; } = string.Empty;
}

public class VoucherAllocationDto
{
    public int Id { get; set; }
    public int? SalesInvoiceId { get; set; }
    public int? PurchaseInvoiceId { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
    public DateTime InvoiceDate { get; set; }
    public decimal InvoiceTotalAmount { get; set; }
    public decimal AllocatedAmount { get; set; }
    public DateTime AllocationDate { get; set; }
    public string? Notes { get; set; }
}

public class VoucherDto
{
    public int Id { get; set; }
    public string VoucherNumber { get; set; } = string.Empty;
    public VoucherType VoucherType { get; set; }
    public DateTime VoucherDate { get; set; }
    public decimal TotalAmount { get; set; }
    public string Description { get; set; } = string.Empty;
    public string Reference { get; set; } = string.Empty;
    
    public PaymentMethod PaymentMethod { get; set; }
    
    // Derived main account
    public int AccountId { get; set; }
    public string AccountCode { get; set; } = string.Empty;
    public string AccountNameAr { get; set; } = string.Empty;
    
    public int? SafeId { get; set; }
    public string? SafeName { get; set; }
    public int? BankId { get; set; }
    public string? BankName { get; set; }

    public int? CurrencyId { get; set; }
    public string CurrencyCode { get; set; } = string.Empty;
    public decimal ExchangeRate { get; set; } = 1m;

    public string? CheckNumber { get; set; }
    public DateTime? CheckDate { get; set; }
    public string? CheckBankName { get; set; }
    public CheckStatus CheckStatus { get; set; }
    public DateTime? CheckClearedDate { get; set; }
    public int? CheckClearingJournalEntryId { get; set; }
    public string? CheckBounceReason { get; set; }

    public int? JournalEntryId { get; set; }
    public string? JournalEntryNumber { get; set; }
    public JournalEntryStatus? JournalEntryStatus { get; set; }
    
    public List<VoucherLineDto> Lines { get; set; } = new();
    public List<VoucherAllocationDto> Allocations { get; set; } = new();
}
