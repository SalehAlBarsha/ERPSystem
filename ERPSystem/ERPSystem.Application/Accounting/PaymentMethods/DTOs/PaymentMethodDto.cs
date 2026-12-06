using ERPSystem.Domain.Accounting.Enums;

namespace ERPSystem.Application.Accounting.PaymentMethods.DTOs;

public class PaymentMethodDto
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string? NameEn { get; set; }
    public PaymentMethodType Type { get; set; }
    public string TypeName => Type switch
    {
        PaymentMethodType.Cash => "نقدي",
        PaymentMethodType.BankCard => "بطاقة مصرفية",
        PaymentMethodType.BankTransfer => "تحويل مصرفي",
        PaymentMethodType.Credit => "آجل / ذمم",
        PaymentMethodType.Other => "أخرى",
        _ => ""
    };
    public bool IsActive { get; set; }

    public int? AccountId { get; set; }
    public string? AccountName { get; set; }
    public int? BankId { get; set; }
    public string? BankName { get; set; }
    public int? SafeId { get; set; }
    public string? SafeName { get; set; }

    public bool RequiresReference { get; set; }
    public bool AllowRefund { get; set; }
    public decimal AdjustmentRate { get; set; }
    public int? IntermediaryAccountId { get; set; }
    public string? IntermediaryAccountName { get; set; }
    public bool UseIntermediaryAccount { get; set; }
}
