using ERPSystem.Domain.Common;
using System;

namespace ERPSystem.Domain.HR.Entities;

public class PayrollLine : BaseEntity
{
    public int PayrollId { get; set; }
    public Payroll Payroll { get; set; } = null!;

    public int EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;

    public decimal BasicSalary { get; set; }
    public decimal HousingAllowance { get; set; }
    public decimal TransportationAllowance { get; set; }
    public decimal OtherAllowances { get; set; }

    public decimal AbsenceDeductions { get; set; }
    public decimal OtherDeductions { get; set; }

    public decimal NetSalary { get; set; }
    public string? Notes { get; set; }
}
