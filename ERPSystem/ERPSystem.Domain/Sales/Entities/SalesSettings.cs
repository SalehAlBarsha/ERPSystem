using ERPSystem.Domain.Common;
using ERPSystem.Domain.Sales.Enums;

namespace ERPSystem.Domain.Sales.Entities;

public class SalesSettings : AuditableEntity
{
    public string SalesInvoicePrefix { get; set; } = "SINV-";
    public string SalesQuotePrefix { get; set; } = "SQ-";
    public string TradeInPrefix { get; set; } = "TI-";
    public string ClearingPrefix { get; set; } = "CLR-";
    
    public InvoiceCorrectionMethod CorrectionMethod { get; set; } = InvoiceCorrectionMethod.CancelAndRecreate;
    
    public bool RequireGuarantorForInstallments { get; set; } = true;
    public bool RequireGuarantorPin { get; set; } = true;
    
    public int? DefaultSalesBranchId { get; set; }
    public int? DefaultSalesWarehouseId { get; set; }
}
