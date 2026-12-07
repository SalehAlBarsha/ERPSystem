using ERPSystem.Domain.POS.Enums;
using System.Collections.Generic;

namespace ERPSystem.Application.POS.DTOs;

public class PosConfigDto
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string? NameEn { get; set; }
    public bool IsActive { get; set; }
    public bool IsMaster { get; set; }

    // الفرع
    public int? BranchId { get; set; }
    public string? BranchName { get; set; }

    // المستودع والموقع
    public int DefaultWarehouseId { get; set; }
    public string DefaultWarehouseName { get; set; } = string.Empty;
    public bool AllowMultipleWarehouses { get; set; }

    // الإعدادات المالية
    public int DefaultPriceListId { get; set; }
    public string DefaultPriceListName { get; set; } = string.Empty;
    public int CashPaymentMethodId { get; set; }
    public string CashPaymentMethodName { get; set; } = string.Empty;

    // الحسابات
    public int? RevenueAccountId { get; set; }
    public string RevenueAccountName { get; set; } = string.Empty;
    public int? CostOfGoodsAccountId { get; set; }
    public string CostOfGoodsAccountName { get; set; } = string.Empty;
    public int? InventoryAccountId { get; set; }
    public string InventoryAccountName { get; set; } = string.Empty;
    public int? TaxAccountId { get; set; }
    public string? TaxAccountName { get; set; }
    public int? DiscountAccountId { get; set; }
    public string? DiscountAccountName { get; set; }
    public int? CustomerReceivableAccountId { get; set; }
    public string? CustomerReceivableAccountName { get; set; }

    public int? DefaultCustomerId { get; set; }
    public string? DefaultCustomerName { get; set; }
    public int? SafeId { get; set; }
    public string? SafeName { get; set; }
    public int? CostCenterId { get; set; }
    public string? CostCenterName { get; set; }

    // إعدادات التشغيل
    public bool EnableTax { get; set; } = true;
    public decimal TaxRate { get; set; }
    public bool TaxInclusive { get; set; }
    public int RefundDaysLimit { get; set; }
    public decimal CashDropThreshold { get; set; }
    public bool AllowNegativeInventory { get; set; }
    public bool AllowCreditSale { get; set; }
    public bool RequireCustomerForCredit { get; set; }

    // طباعة
    public string? ReceiptHeader { get; set; }
    public string? ReceiptFooter { get; set; }
    public string? PrinterName { get; set; }
    public PrinterType PrinterType { get; set; }
    public string PrinterTypeName => PrinterType switch
    {
        PrinterType.Browser => "طباعة المتصفح",
        PrinterType.EscPos58mm => "حرارية 58mm (ESC/POS)",
        PrinterType.EscPos80mm => "حرارية 80mm (ESC/POS)",
        _ => ""
    };
    public int PrinterWidth { get; set; }

    public List<PosConfigPaymentMethodDto> PaymentMethods { get; set; } = new();
    public List<PosConfigWarehouseDto> Warehouses { get; set; } = new();
}

public class PosConfigWarehouseDto
{
    public int WarehouseId { get; set; }
    public string WarehouseName { get; set; } = string.Empty;
    public bool IsDefault { get; set; }
}

public class PosConfigPaymentMethodDto
{
    public int PaymentMethodId { get; set; }
    public string PaymentMethodName { get; set; } = string.Empty;
    public string PaymentMethodCode { get; set; } = string.Empty;
    public bool IsDefault { get; set; }
    public int SortOrder { get; set; }
    public bool RequiresReference { get; set; }
    public int? BankId { get; set; }
    public string? BankName { get; set; }
}

public class PosConfigPaymentMethodInputDto
{
    public int PaymentMethodId { get; set; }
    public bool RequiresReference { get; set; }
    public int? BankId { get; set; }
}

