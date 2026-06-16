using ERPSystem.Domain.Common;
using ERPSystem.Domain.POS.Entities;

namespace ERPSystem.Domain.Sales.Entities;

public class SalesInvoicePayment : BaseEntity
{
    public int SalesInvoiceId { get; set; }
    public SalesInvoice SalesInvoice { get; set; } = null!;

    public int PaymentMethodId { get; set; }
    public PaymentMethod PaymentMethod { get; set; } = null!;

    public decimal Amount { get; set; }
    public string? Reference { get; set; }
}
