using ERPSystem.Domain.Common;
using ERPSystem.Domain.Identity.Entities;
using ERPSystem.Domain.Accounting.Entities;
using System;

namespace ERPSystem.Domain.HR.Entities;

public class Employee : AuditableEntity
{
    public string EmployeeNumber { get; set; } = string.Empty;
    public string FirstNameAr { get; set; } = string.Empty;
    public string LastNameAr { get; set; } = string.Empty;
    public string? FirstNameEn { get; set; }
    public string? LastNameEn { get; set; }
    public DateTime HireDate { get; set; }
    public bool IsActive { get; set; } = true;

    // Department Relationship
    public int? DepartmentId { get; set; }
    public Department? Department { get; set; }

    // Position Relationship
    public int? PositionId { get; set; }
    public Position? Position { get; set; }

    // Cost Center Relationship
    public int? CostCenterId { get; set; }
    public CostCenter? CostCenter { get; set; }

    // Link to System User
    public int? UserId { get; set; }
    public AppUser? User { get; set; }

    // Attendance Policy
    public int? AttendancePolicyId { get; set; }
    public AttendancePolicy? AttendancePolicy { get; set; }

    // Contract Details
    public string? ContractNumber { get; set; }
    public DateTime? ContractStartDate { get; set; }
    public DateTime? ContractEndDate { get; set; }
    public string? ContractType { get; set; }

    // Financial Details
    public decimal BasicSalary { get; set; }
    public decimal HousingAllowance { get; set; }
    public decimal TransportationAllowance { get; set; }
    public decimal OtherAllowances { get; set; }

    // Bank Details
    public string? BankName { get; set; }
    public string? BankAccountNumber { get; set; }
    public string? IBAN { get; set; }
}
