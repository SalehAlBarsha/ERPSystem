using ERPSystem.Domain.Common;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.System.Entities;
using ERPSystem.Domain.Inventory.Entities;
using ERPSystem.Domain.HR.Entities;
using ERPSystem.Domain.Sales.Enums;

namespace ERPSystem.Domain.Sales.Entities;

public class SalesInvoice : AuditableEntity
{
    public string InvoiceNumber { get; set; } = string.Empty;
    public DateTime InvoiceDate { get; set; }
    public SalesInvoiceType InvoiceType { get; set; }
    public SalesInvoiceStatus Status { get; set; } = SalesInvoiceStatus.Draft;
    
    // العلاقات الأساسية
    public int CustomerId { get; set; }
    public Customer Customer { get; set; } = null!;
    
    public int BranchId { get; set; }
    public Branch Branch { get; set; } = null!;
    
    public int WarehouseId { get; set; }
    public Warehouse Warehouse { get; set; } = null!;
    
    public int? PriceListId { get; set; }
    public PriceList? PriceList { get; set; }

    // القيم المالية
    public decimal SubTotal { get; set; }               // المجموع قبل الضريبة والخصم
    public decimal DiscountAmount { get; set; }         // الخصم المباشر
    public decimal DiscountPercentage { get; set; }     // نسبة الخصم
    public decimal TaxAmount { get; set; }              // قيمة الضريبة
    public decimal TotalAmount { get; set; }            // الإجمالي النهائي
    public decimal PaidAmount { get; set; }             // المبلغ المدفوع نقداً/بنكياً عند البيع
    public decimal RemainingAmount { get; set; }        // المتبقي (الذمة المدينة)
    
    // تفاصيل البيع الآجل والأقساط
    public int? GuarantorEmployeeId { get; set; }       // الموظف الضامن (اختياري)
    public Employee? GuarantorEmployee { get; set; }
    public string? GuarantorPinSignature { get; set; }  // بصمة توقيع الضامن الرقمية (PIN مشفر)
    public string? CustomerSignature { get; set; }        // التوقيع الإلكتروني للعميل (Base64)
    
    // المراجع والقيود المحاسبية
    public int? SourceQuoteId { get; set; }             // عرض السعر المصدر
    public SalesQuote? SourceQuote { get; set; }
    
    public int? JournalEntryId { get; set; }            // القيد المحاسبي المولد
    public JournalEntry? JournalEntry { get; set; }
    
    // التعديل بالقيود العكسية
    public int? ModifiedFromInvoiceId { get; set; }     // الفاتورة الأصلية الملغاة
    public SalesInvoice? ModifiedFromInvoice { get; set; }
    
    public string? Notes { get; set; }

    // الربط مع الجداول التابعة
    public ICollection<SalesInvoiceLine> Lines { get; set; } = new List<SalesInvoiceLine>();
    public ICollection<InstallmentSchedule> Installments { get; set; } = new List<InstallmentSchedule>();
    public ICollection<SalesInvoicePayment> Payments { get; set; } = new List<SalesInvoicePayment>();
}
