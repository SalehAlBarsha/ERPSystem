using ERPSystem.Domain.Common;
using ERPSystem.Domain.Identity.Entities;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.POS.Enums;

namespace ERPSystem.Domain.POS.Entities;

public class PosSession : AuditableEntity
{
    public string SessionNumber { get; set; } = string.Empty;           // رقم تسلسلي فريد
    public int PosConfigId { get; set; }
    public PosConfig PosConfig { get; set; } = null!;

    // معلومات الكاشير
    public int OpenedByUserId { get; set; }
    public AppUser OpenedByUser { get; set; } = null!;
    public int? ClosedByUserId { get; set; }
    public AppUser? ClosedByUser { get; set; }

    // التوقيتات
    public DateTime OpenedAt { get; set; }
    public DateTime? ClosedAt { get; set; }

    // الأرصدة
    public decimal OpeningBalance { get; set; }         // العهدة الافتتاحية
    public decimal? ClosingBalance { get; set; }        // الرصيد الفعلي عند الإغلاق
    public decimal? ExpectedBalance { get; set; }       // الرصيد الدفتري المتوقع
    public decimal? Difference { get; set; }            // العجز / الزيادة
    public string? DifferenceNotes { get; set; }        // ملاحظات العجز

    // الحالة
    public PosSessionStatus Status { get; set; }        // Open, SoftClosed, HardClosed
    public bool IsSynced { get; set; }                  // هل تمت المزامنة؟
    public DateTime? SyncedAt { get; set; }

    // القيد المحاسبي المجمع
    public int? JournalEntryId { get; set; }
    public JournalEntry? JournalEntry { get; set; }

    // قيد التكلفة المجمع
    public int? CogsJournalEntryId { get; set; }
    public JournalEntry? CogsJournalEntry { get; set; }

    public ICollection<PosOrder> Orders { get; set; } = new List<PosOrder>();
    public ICollection<PosCashMovement> CashMovements { get; set; } = new List<PosCashMovement>();
}
