using ERPSystem.Domain.Accounting.Enums;
using ERPSystem.Domain.Common;

namespace ERPSystem.Domain.Accounting.Entities;

public class FixedAssetCategory : AuditableEntity
{
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string? NameEn { get; set; }

    public int AssetAccountId { get; set; }
    public Account AssetAccount { get; set; } = null!;

    public int AccumulatedDepreciationAccountId { get; set; }
    public Account AccumulatedDepreciationAccount { get; set; } = null!;

    public int DepreciationExpenseAccountId { get; set; }
    public Account DepreciationExpenseAccount { get; set; } = null!;

    public int DefaultUsefulLifeMonths { get; set; } = 60;
    public bool IsActive { get; set; } = true;
}

public class FixedAsset : AuditableEntity
{
    public string AssetCode { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string? NameEn { get; set; }

    public int CategoryId { get; set; }
    public FixedAssetCategory Category { get; set; } = null!;

    public int? CostCenterId { get; set; }
    public CostCenter? CostCenter { get; set; }

    public DateTime PurchaseDate { get; set; }
    public DateTime DepreciationStartDate { get; set; }
    public decimal PurchaseCost { get; set; }
    public decimal SalvageValue { get; set; }
    public int UsefulLifeMonths { get; set; } = 60;

    public decimal AccumulatedDepreciation { get; set; }
    public DateTime? LastDepreciationDate { get; set; }
    public AssetStatus Status { get; set; } = AssetStatus.Active;
    public string? SerialNumber { get; set; }
    public string? Notes { get; set; }

    public ICollection<AssetDepreciationEntry> DepreciationEntries { get; set; } = new List<AssetDepreciationEntry>();
}

public class AssetDepreciationEntry : AuditableEntity
{
    public int FixedAssetId { get; set; }
    public FixedAsset FixedAsset { get; set; } = null!;

    public int PeriodYear { get; set; }
    public int PeriodMonth { get; set; }
    public DateTime DepreciationDate { get; set; }
    public decimal Amount { get; set; }

    public int JournalEntryId { get; set; }
    public JournalEntry JournalEntry { get; set; } = null!;
}
