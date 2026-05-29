using ERPSystem.Application.Procurement.PurchaseRequests.Commands;
using ERPSystem.Application.Procurement.PurchaseRequests.DTOs;
using ERPSystem.Application.Procurement.SupplierQuotations.Commands;
using ERPSystem.Application.Procurement.SupplierQuotations.DTOs;
using ERPSystem.Application.Procurement.SupplierQuotations.Queries;
using ERPSystem.Application.Procurement.PurchaseOrders.Commands;
using ERPSystem.Application.Procurement.PurchaseOrders.DTOs;
using ERPSystem.Application.Procurement.GoodsReceipts.Commands;
using ERPSystem.Application.Procurement.GoodsReceipts.DTOs;
using ERPSystem.Application.Procurement.ReceiptInspections.Commands;
using ERPSystem.Application.Procurement.ReceiptInspections.DTOs;
using ERPSystem.Application.Procurement.Settings.Commands;
using ERPSystem.Application.Procurement.Settings.DTOs;
using ERPSystem.Application.Procurement.FollowUps.Commands;
using ERPSystem.Application.Procurement.FollowUps.DTOs;
using ERPSystem.Application.Common.Models;

namespace ERPSystem.Services.Procurement;

public interface IProcurementService
{
    // Purchase Requests
    Task<List<PurchaseRequestDto>> GetPurchaseRequestsAsync();
    Task<PurchaseRequestDto> GetPurchaseRequestByIdAsync(int id);
    Task<int> CreatePurchaseRequestAsync(CreatePurchaseRequestCommand command);
    Task UpdatePurchaseRequestAsync(UpdatePurchaseRequestCommand command);
    Task DeletePurchaseRequestAsync(int id);
    Task UpdatePurchaseRequestStatusAsync(UpdatePurchaseRequestStatusCommand command);

    // Supplier Quotations
    Task<List<SupplierQuotationDto>> GetSupplierQuotationsAsync();
    Task<SupplierQuotationDto> GetSupplierQuotationByIdAsync(int id);
    Task<QuotationComparisonResultDto> CompareQuotationsAsync(int purchaseRequestId);
    Task<int> CreateSupplierQuotationAsync(CreateSupplierQuotationCommand command);
    Task UpdateSupplierQuotationAsync(UpdateSupplierQuotationCommand command);
    Task DeleteSupplierQuotationAsync(int id);

    // Purchase Orders
    Task<List<PurchaseOrderDto>> GetPurchaseOrdersAsync();
    Task<PagedResult<PurchaseOrderDto>> GetPurchaseOrdersPagedAsync(string? search, int pageNumber, int pageSize, string? sortLabel, string? sortDirection);
    Task<PurchaseOrderDto> GetPurchaseOrderByIdAsync(int id);
    Task<int> CreatePurchaseOrderAsync(CreatePurchaseOrderCommand command);
    Task UpdatePurchaseOrderAsync(UpdatePurchaseOrderCommand command);
    Task DeletePurchaseOrderAsync(int id);
    Task UpdatePurchaseOrderStatusAsync(UpdatePurchaseOrderStatusCommand command);

    // Goods Receipts
    Task<List<GoodsReceiptDto>> GetGoodsReceiptsAsync();
    Task<PagedResult<GoodsReceiptDto>> GetGoodsReceiptsPagedAsync(string? search, int pageNumber, int pageSize, string? sortLabel, string? sortDirection);
    Task<GoodsReceiptDto> GetGoodsReceiptByIdAsync(int id);
    Task<int> CreateGoodsReceiptAsync(CreateGoodsReceiptCommand command);
    Task UpdateGoodsReceiptAsync(UpdateGoodsReceiptCommand command);
    Task<UpdateGoodsReceiptStatusResult> UpdateGoodsReceiptStatusAsync(UpdateGoodsReceiptStatusCommand command);

    // Receipt Inspections
    Task<List<ReceiptInspectionDto>> GetReceiptInspectionsAsync();
    Task<ReceiptInspectionDto> GetReceiptInspectionByIdAsync(int id);
    Task<int> CreateReceiptInspectionAsync(CreateReceiptInspectionCommand command);

    // Settings
    Task<ProcurementSettingsDto> GetProcurementSettingsAsync();
    Task UpdateProcurementSettingsAsync(UpdateProcurementSettingsCommand command);

    // Follow-ups
    Task<List<SupplierFollowUpDto>> GetSupplierFollowUpsAsync();
    Task<SupplierFollowUpDto> GetSupplierFollowUpByIdAsync(int id);
    Task<int> CreateSupplierFollowUpAsync(CreateSupplierFollowUpCommand command);
}
