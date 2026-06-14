using ERPSystem.Domain.Common;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.System.Entities;
using ERPSystem.Domain.Sales.Enums;

namespace ERPSystem.Domain.Sales.Entities;

public class SalesQuote : AuditableEntity
{
    public string QuoteNumber { get; set; } = string.Empty;
    public DateTime QuoteDate { get; set; }
    public DateTime? ExpiryDate { get; set; }
    public QuoteStatus Status { get; set; } = QuoteStatus.Draft;
    
    public int CustomerId { get; set; }
    public Customer Customer { get; set; } = null!;
    
    public int BranchId { get; set; }
    public Branch Branch { get; set; } = null!;
    
    public decimal SubTotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalAmount { get; set; }
    
    public string? Notes { get; set; }

    public ICollection<SalesQuoteLine> Lines { get; set; } = new List<SalesQuoteLine>();
}
