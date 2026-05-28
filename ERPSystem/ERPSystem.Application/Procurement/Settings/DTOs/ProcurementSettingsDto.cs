using ERPSystem.Domain.Procurement.Enums;

namespace ERPSystem.Application.Procurement.Settings.DTOs;

public class ProcurementSettingsDto
{
    public int Id { get; set; }
    public string PurchaseRequestPrefix { get; set; } = string.Empty;
    public string PurchaseOrderPrefix { get; set; } = string.Empty;
    public string GoodsReceiptPrefix { get; set; } = string.Empty;
    public string ReceiptInspectionPrefix { get; set; } = string.Empty;
    public bool RequireApprovalForPurchaseRequest { get; set; }
    public bool RequireApprovalForPurchaseOrder { get; set; }
    public InspectionTiming DefaultInspectionTiming { get; set; }
    public string? DefaultPurchaseOrderTerms { get; set; }
}
