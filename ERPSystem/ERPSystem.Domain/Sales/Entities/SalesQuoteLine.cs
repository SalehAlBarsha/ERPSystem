using ERPSystem.Domain.Common;
using ERPSystem.Domain.Inventory.Entities;
using ERPSystem.Domain.Sales.Enums;

namespace ERPSystem.Domain.Sales.Entities;

public class SalesQuoteLine : BaseEntity
{
    public int SalesQuoteId { get; set; }
    public SalesQuote SalesQuote { get; set; } = null!;
    
    public InvoiceLineType LineType { get; set; }
    
    public int? ItemId { get; set; }
    public Item? Item { get; set; }
    
    public string? FreeTextDescription { get; set; }
    
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal DiscountPercentage { get; set; }
    public decimal LineTotal { get; set; }
}
