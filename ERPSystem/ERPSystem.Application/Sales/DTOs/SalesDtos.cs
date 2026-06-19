using System;
using System.Collections.Generic;
using ERPSystem.Domain.Sales.Enums;

namespace ERPSystem.Application.Sales.DTOs;

public class SalesSettingsDto
{
    public int Id { get; set; }
    public string SalesInvoicePrefix { get; set; } = "SINV-";
    public string SalesQuotePrefix { get; set; } = "SQ-";
    public string TradeInPrefix { get; set; } = "TI-";
    public string ClearingPrefix { get; set; } = "CLR-";
    public InvoiceCorrectionMethod CorrectionMethod { get; set; }
    public bool RequireGuarantorForInstallments { get; set; }
    public bool RequireGuarantorPin { get; set; }
    public int? DefaultSalesBranchId { get; set; }
    public int? DefaultSalesWarehouseId { get; set; }
    public bool ShowOnlyAvailableItems { get; set; }
    public decimal DefaultTaxRate { get; set; }
    public bool AutoPostJournalEntries { get; set; }
    public bool SplitJournalEntries { get; set; }
}


public class SalesPostingRuleDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int? BranchId { get; set; }
    public string? BranchName { get; set; }
    public int? ItemCategoryId { get; set; }
    public string? ItemCategoryName { get; set; }
    public int? ItemId { get; set; }
    public string? ItemName { get; set; }
    public int RevenueAccountId { get; set; }
    public string RevenueAccountName { get; set; } = string.Empty;
    public string RevenueAccountCode { get; set; } = string.Empty;
    public int CostOfGoodsAccountId { get; set; }
    public string CostOfGoodsAccountName { get; set; } = string.Empty;
    public string CostOfGoodsAccountCode { get; set; } = string.Empty;
    public int InventoryAccountId { get; set; }
    public string InventoryAccountName { get; set; } = string.Empty;
    public string InventoryAccountCode { get; set; } = string.Empty;
    public int? DiscountAccountId { get; set; }
    public string? DiscountAccountName { get; set; }
    public string? DiscountAccountCode { get; set; }
    public int? TaxAccountId { get; set; }
    public string? TaxAccountName { get; set; }
    public string? TaxAccountCode { get; set; }
}

public class SalesInvoiceDto
{
    public int Id { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
    public DateTime InvoiceDate { get; set; }
    public SalesInvoiceType InvoiceType { get; set; }
    public SalesInvoiceStatus Status { get; set; }
    public int CustomerId { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public int BranchId { get; set; }
    public string BranchName { get; set; } = string.Empty;
    public int WarehouseId { get; set; }
    public string WarehouseName { get; set; } = string.Empty;
    public int? PriceListId { get; set; }
    public string? PriceListName { get; set; }
    public decimal SubTotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal DiscountPercentage { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal RemainingAmount { get; set; }
    public int? GuarantorEmployeeId { get; set; }
    public string? GuarantorEmployeeName { get; set; }
    public string? GuarantorPinSignature { get; set; }
    public string? CustomerSignature { get; set; }
    public int? SourceQuoteId { get; set; }
    public string? SourceQuoteNumber { get; set; }
    public int? JournalEntryId { get; set; }
    public string? JournalEntryNumber { get; set; }
    public int? CostJournalEntryId { get; set; }
    public string? CostJournalEntryNumber { get; set; }
    public int? PaymentJournalEntryId { get; set; }
    public string? PaymentJournalEntryNumber { get; set; }
    public int? ModifiedFromInvoiceId { get; set; }
    public string? ModifiedFromInvoiceNumber { get; set; }
    public string? Notes { get; set; }
    public int? PaymentVoucherId { get; set; }
    public string? PaymentVoucherNumber { get; set; }
    public List<SalesInvoiceLineDto> Lines { get; set; } = new();
    public List<InstallmentScheduleDto> Installments { get; set; } = new();
    public List<SalesInvoicePaymentDto> Payments { get; set; } = new();
}

public class SalesInvoiceLineDto
{
    public int Id { get; set; }
    public int SalesInvoiceId { get; set; }
    public InvoiceLineType LineType { get; set; }
    public int? ItemId { get; set; }
    public string? ItemName { get; set; }
    public string? ItemCode { get; set; }
    public int? ItemSerialId { get; set; }
    public string? ItemSerialNumber { get; set; }
    public string? FreeTextDescription { get; set; }
    public int? SourceQuoteLineId { get; set; }
    public decimal? OriginalQuotePrice { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal DiscountPercentage { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TaxPercentage { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal LineTotal { get; set; }
    public decimal CostPrice { get; set; }
    public decimal ProfitAmount { get; set; }
    public int LineOrder { get; set; }
}

public class SalesInvoicePaymentDto
{
    public int Id { get; set; }
    public int PaymentMethodId { get; set; }
    public string PaymentMethodName { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string? Reference { get; set; }
}

public class SalesInvoicePaymentInput
{
    public int PaymentMethodId { get; set; }
    public decimal Amount { get; set; }
    public string? Reference { get; set; }
}

public class SalesQuoteDto
{
    public int Id { get; set; }
    public string QuoteNumber { get; set; } = string.Empty;
    public DateTime QuoteDate { get; set; }
    public DateTime? ExpiryDate { get; set; }
    public QuoteStatus Status { get; set; }
    public int CustomerId { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public int BranchId { get; set; }
    public string BranchName { get; set; } = string.Empty;
    public decimal SubTotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public string? Notes { get; set; }
    public List<SalesQuoteLineDto> Lines { get; set; } = new();
}

public class SalesQuoteLineDto
{
    public int Id { get; set; }
    public int SalesQuoteId { get; set; }
    public InvoiceLineType LineType { get; set; }
    public int? ItemId { get; set; }
    public string? ItemName { get; set; }
    public string? ItemCode { get; set; }
    public string? FreeTextDescription { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal DiscountPercentage { get; set; }
    public decimal LineTotal { get; set; }
}

public class InstallmentScheduleDto
{
    public int Id { get; set; }
    public int SalesInvoiceId { get; set; }
    public string SalesInvoiceNumber { get; set; } = string.Empty;
    public int InstallmentNumber { get; set; }
    public DateTime DueDate { get; set; }
    public decimal Amount { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal RemainingAmount { get; set; }
    public InstallmentStatus Status { get; set; }
    public DateTime? PaidDate { get; set; }
    public int? PosPaymentId { get; set; }
    public string? Notes { get; set; }
}

public class CustomerLedgerDto
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public DateTime TransactionDate { get; set; }
    public string TransactionType { get; set; } = string.Empty;
    public string ReferenceNumber { get; set; } = string.Empty;
    public int? ReferenceId { get; set; }
    public decimal Debit { get; set; }
    public decimal Credit { get; set; }
    public decimal RunningBalance { get; set; }
    public string? Notes { get; set; }
}

public class ClearingTransactionDto
{
    public int Id { get; set; }
    public string ClearingNumber { get; set; } = string.Empty;
    public DateTime TransactionDate { get; set; }
    public decimal Amount { get; set; }
    public int CustomerId { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public int VendorId { get; set; }
    public string VendorName { get; set; } = string.Empty;
    public int? JournalEntryId { get; set; }
    public string? JournalEntryNumber { get; set; }
    public string? Notes { get; set; }
}

public class TradeInTransactionDto
{
    public int Id { get; set; }
    public string TransactionNumber { get; set; } = string.Empty;
    public DateTime TransactionDate { get; set; }
    public int CustomerId { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public int ItemId { get; set; }
    public string ItemName { get; set; } = string.Empty;
    public string DeviceDescription { get; set; } = string.Empty;
    public string SerialNumber { get; set; } = string.Empty;
    public string DeviceCondition { get; set; } = string.Empty;
    public decimal PurchasePrice { get; set; }
    public string SettlementType { get; set; } = string.Empty;
    public int? DestinationWarehouseId { get; set; }
    public string? DestinationWarehouseName { get; set; }
    public int BranchId { get; set; }
    public string BranchName { get; set; } = string.Empty;
    public int? SalesInvoiceId { get; set; }
    public string? SalesInvoiceNumber { get; set; }
    public int? JournalEntryId { get; set; }
    public string? JournalEntryNumber { get; set; }
    public string? Notes { get; set; }
}
