using ERPSystem.Domain.Common;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Inventory.Entities;
using ERPSystem.Domain.System.Entities;

namespace ERPSystem.Domain.Sales.Entities;

public class TradeInTransaction : AuditableEntity
{
    public string TransactionNumber { get; set; } = string.Empty;
    public DateTime TransactionDate { get; set; }
    
    public int CustomerId { get; set; }
    public Customer Customer { get; set; } = null!;
    
    public int ItemId { get; set; }
    public Item Item { get; set; } = null!;
    
    public string DeviceDescription { get; set; } = string.Empty;
    public string SerialNumber { get; set; } = string.Empty;
    public string DeviceCondition { get; set; } = string.Empty; // ممتاز، جيد جداً، جيد، مقبول...
    
    public decimal PurchasePrice { get; set; }                 // سعر الشراء المقدر
    public string SettlementType { get; set; } = "InvoiceOffset"; // InvoiceOffset (خصم من فاتورة جديدة) أو CashOut (دفع كاش للعميل)
    
    public int? DestinationWarehouseId { get; set; }            // مستودع الأجهزة المستعملة المستلمة
    public Warehouse? DestinationWarehouse { get; set; }
    
    public int BranchId { get; set; }
    public Branch Branch { get; set; } = null!;
    
    public int? SalesInvoiceId { get; set; }                   // الفاتورة المستفيدة من الخصم إن وجدت
    public SalesInvoice? SalesInvoice { get; set; }
    
    public int? JournalEntryId { get; set; }
    public JournalEntry? JournalEntry { get; set; }
    
    public string? Notes { get; set; }
}
