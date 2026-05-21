using ERPSystem.Domain.Common;
using ERPSystem.Domain.HR.Enums;
using ERPSystem.Domain.Accounting.Entities;
using System;
using System.Collections.Generic;

namespace ERPSystem.Domain.HR.Entities;

public class Payroll : AuditableEntity
{
    public string PeriodName { get; set; } = string.Empty; // e.g. "مايو 2026"
    
    public int FiscalPeriodId { get; set; }
    public FiscalPeriod FiscalPeriod { get; set; } = null!;

    public DateTime IssueDate { get; set; }
    public PayrollStatus Status { get; set; } = PayrollStatus.Draft;

    public decimal TotalBasicSalary { get; set; }
    public decimal TotalAllowances { get; set; }
    public decimal TotalDeductions { get; set; }
    public decimal TotalNetSalary { get; set; }

    // Linked journal entry created upon approval
    public int? JournalEntryId { get; set; }
    public JournalEntry? JournalEntry { get; set; }

    public ICollection<PayrollLine> Lines { get; set; } = new List<PayrollLine>();
}
