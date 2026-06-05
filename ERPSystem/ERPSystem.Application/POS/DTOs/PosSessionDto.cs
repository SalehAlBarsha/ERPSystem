using ERPSystem.Domain.POS.Enums;
using System;

namespace ERPSystem.Application.POS.DTOs;

public class PosSessionDto
{
    public int Id { get; set; }
    public string SessionNumber { get; set; } = string.Empty;
    public int PosConfigId { get; set; }
    public string PosConfigName { get; set; } = string.Empty;

    // كاشير
    public int OpenedByUserId { get; set; }
    public string OpenedByUserName { get; set; } = string.Empty;
    public int? ClosedByUserId { get; set; }
    public string? ClosedByUserName { get; set; }

    public DateTime OpenedAt { get; set; }
    public DateTime? ClosedAt { get; set; }

    public decimal OpeningBalance { get; set; }
    public decimal? ClosingBalance { get; set; }
    public decimal? ExpectedBalance { get; set; }
    public decimal? Difference { get; set; }
    public string? DifferenceNotes { get; set; }

    public PosSessionStatus Status { get; set; }
    public string StatusName => Status switch
    {
        PosSessionStatus.Open => "مفتوحة",
        PosSessionStatus.SoftClosed => "مغلقة مؤقتاً (بانتظار المراجعة)",
        PosSessionStatus.HardClosed => "مغلقة نهائياً ومرحلة",
        _ => ""
    };

    public bool IsSynced { get; set; }
    public DateTime? SyncedAt { get; set; }
    public int? JournalEntryId { get; set; }
    public string? JournalEntryNumber { get; set; }
    public int? CogsJournalEntryId { get; set; }
    public string? CogsJournalEntryNumber { get; set; }
}
