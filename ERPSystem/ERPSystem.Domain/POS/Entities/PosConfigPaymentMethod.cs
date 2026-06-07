using ERPSystem.Domain.Common;
using ERPSystem.Domain.Accounting.Entities;

namespace ERPSystem.Domain.POS.Entities;

public class PosConfigPaymentMethod : BaseEntity
{
    public int PosConfigId { get; set; }
    public PosConfig PosConfig { get; set; } = null!;
    public int PaymentMethodId { get; set; }
    public PaymentMethod PaymentMethod { get; set; } = null!;
    public bool IsDefault { get; set; }
    public int SortOrder { get; set; }

    public bool RequiresReference { get; set; }
    public int? BankId { get; set; }
    public Bank? Bank { get; set; }
}

