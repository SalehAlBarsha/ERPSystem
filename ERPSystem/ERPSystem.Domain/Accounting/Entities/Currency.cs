using ERPSystem.Domain.Common;

namespace ERPSystem.Domain.Accounting.Entities;

public class Currency : AuditableEntity
{
    public string Code { get; set; } = string.Empty; // e.g., USD, SAR
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public decimal ExchangeRate { get; set; } = 1m;
    public bool IsBaseCurrency { get; set; } = false;
    public bool IsActive { get; set; } = true;
}
