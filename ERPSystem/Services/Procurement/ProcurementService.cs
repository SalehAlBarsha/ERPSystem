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
using System.Net.Http.Json;
using ERPSystem.Services;

namespace ERPSystem.Services.Procurement;

public class ProcurementService : IProcurementService
{
    private readonly HttpClient _http;
    public ProcurementService(HttpClient http) => _http = http;

    public async Task<List<PurchaseRequestDto>> GetPurchaseRequestsAsync() => await _http.GetFromJsonAsync<List<PurchaseRequestDto>>("api/PurchaseRequests") ?? new();
    public async Task<PurchaseRequestDto> GetPurchaseRequestByIdAsync(int id) => await _http.GetFromJsonAsync<PurchaseRequestDto>($"api/PurchaseRequests/{id}") ?? throw new Exception("Not found");
    public async Task<int> CreatePurchaseRequestAsync(CreatePurchaseRequestCommand command)
    {
        var response = await _http.PostAsJsonAsync("api/PurchaseRequests", command);
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<CreateResponse>();
        return result?.Id ?? 0;
    }
    public async Task UpdatePurchaseRequestAsync(UpdatePurchaseRequestCommand command) => await _http.PutAsJsonAsync($"api/PurchaseRequests/{command.Id}", command).ContinueWith(r => r.Result.EnsureSuccessStatusCode());
    public async Task DeletePurchaseRequestAsync(int id) => await _http.DeleteAsync($"api/PurchaseRequests/{id}").ContinueWith(r => r.Result.EnsureSuccessStatusCode());
    public async Task UpdatePurchaseRequestStatusAsync(UpdatePurchaseRequestStatusCommand command) => await _http.PutAsJsonAsync($"api/PurchaseRequests/{command.Id}/status", command).ContinueWith(r => r.Result.EnsureSuccessStatusCode());

    public async Task<List<SupplierQuotationDto>> GetSupplierQuotationsAsync() => await _http.GetFromJsonAsync<List<SupplierQuotationDto>>("api/SupplierQuotations") ?? new();
    public async Task<SupplierQuotationDto> GetSupplierQuotationByIdAsync(int id) => await _http.GetFromJsonAsync<SupplierQuotationDto>($"api/SupplierQuotations/{id}") ?? throw new Exception("Not found");
    public async Task<QuotationComparisonResultDto> CompareQuotationsAsync(int purchaseRequestId) => await _http.GetFromJsonAsync<QuotationComparisonResultDto>($"api/SupplierQuotations/compare/{purchaseRequestId}") ?? throw new Exception("Not found");
    public async Task<int> CreateSupplierQuotationAsync(CreateSupplierQuotationCommand command)
    {
        var response = await _http.PostAsJsonAsync("api/SupplierQuotations", command);
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<CreateResponse>();
        return result?.Id ?? 0;
    }
    public async Task UpdateSupplierQuotationAsync(UpdateSupplierQuotationCommand command) => await _http.PutAsJsonAsync($"api/SupplierQuotations/{command.Id}", command).ContinueWith(r => r.Result.EnsureSuccessStatusCode());
    public async Task DeleteSupplierQuotationAsync(int id) => await _http.DeleteAsync($"api/SupplierQuotations/{id}").ContinueWith(r => r.Result.EnsureSuccessStatusCode());

    public async Task<List<PurchaseOrderDto>> GetPurchaseOrdersAsync() => await _http.GetFromJsonAsync<List<PurchaseOrderDto>>("api/PurchaseOrders") ?? new();
    public async Task<PagedResult<PurchaseOrderDto>> GetPurchaseOrdersPagedAsync(string? search, int pageNumber, int pageSize, string? sortLabel, string? sortDirection)
    {
        var url = $"api/PurchaseOrders/paged?pageNumber={pageNumber}&pageSize={pageSize}";
        if (!string.IsNullOrWhiteSpace(search)) url += $"&search={Uri.EscapeDataString(search)}";
        if (!string.IsNullOrWhiteSpace(sortLabel)) url += $"&sortLabel={sortLabel}";
        if (!string.IsNullOrWhiteSpace(sortDirection)) url += $"&sortDirection={sortDirection}";
        return await _http.GetFromJsonAsync<PagedResult<PurchaseOrderDto>>(url) ?? new PagedResult<PurchaseOrderDto>(new(), 0, pageNumber, pageSize);
    }
    public async Task<PurchaseOrderDto> GetPurchaseOrderByIdAsync(int id) => await _http.GetFromJsonAsync<PurchaseOrderDto>($"api/PurchaseOrders/{id}") ?? throw new Exception("Not found");
    public async Task<int> CreatePurchaseOrderAsync(CreatePurchaseOrderCommand command)
    {
        var response = await _http.PostAsJsonAsync("api/PurchaseOrders", command);
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<CreateResponse>();
        return result?.Id ?? 0;
    }
    public async Task UpdatePurchaseOrderAsync(UpdatePurchaseOrderCommand command) => await _http.PutAsJsonAsync($"api/PurchaseOrders/{command.Id}", command).ContinueWith(r => r.Result.EnsureSuccessStatusCode());
    public async Task DeletePurchaseOrderAsync(int id) => await _http.DeleteAsync($"api/PurchaseOrders/{id}").ContinueWith(r => r.Result.EnsureSuccessStatusCode());
    public async Task UpdatePurchaseOrderStatusAsync(UpdatePurchaseOrderStatusCommand command) => await _http.PutAsJsonAsync($"api/PurchaseOrders/{command.Id}/status", command).ContinueWith(r => r.Result.EnsureSuccessStatusCode());

    public async Task<List<GoodsReceiptDto>> GetGoodsReceiptsAsync() => await _http.GetFromJsonAsync<List<GoodsReceiptDto>>("api/GoodsReceipts") ?? new();
    public async Task<PagedResult<GoodsReceiptDto>> GetGoodsReceiptsPagedAsync(string? search, int pageNumber, int pageSize, string? sortLabel, string? sortDirection)
    {
        var url = $"api/GoodsReceipts/paged?pageNumber={pageNumber}&pageSize={pageSize}";
        if (!string.IsNullOrWhiteSpace(search)) url += $"&search={Uri.EscapeDataString(search)}";
        if (!string.IsNullOrWhiteSpace(sortLabel)) url += $"&sortLabel={sortLabel}";
        if (!string.IsNullOrWhiteSpace(sortDirection)) url += $"&sortDirection={sortDirection}";
        return await _http.GetFromJsonAsync<PagedResult<GoodsReceiptDto>>(url) ?? new PagedResult<GoodsReceiptDto>(new(), 0, pageNumber, pageSize);
    }
    public async Task<GoodsReceiptDto> GetGoodsReceiptByIdAsync(int id) => await _http.GetFromJsonAsync<GoodsReceiptDto>($"api/GoodsReceipts/{id}") ?? throw new Exception("Not found");
    public async Task<int> CreateGoodsReceiptAsync(CreateGoodsReceiptCommand command)
    {
        var response = await _http.PostAsJsonAsync("api/GoodsReceipts", command);
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<CreateResponse>();
        return result?.Id ?? 0;
    }
    public async Task UpdateGoodsReceiptAsync(UpdateGoodsReceiptCommand command) => await _http.PutAsJsonAsync($"api/GoodsReceipts/{command.Id}", command).ContinueWith(r => r.Result.EnsureSuccessStatusCode());
    public async Task<UpdateGoodsReceiptStatusResult> UpdateGoodsReceiptStatusAsync(UpdateGoodsReceiptStatusCommand command)
    {
        var response = await _http.PutAsJsonAsync($"api/GoodsReceipts/{command.Id}/status", command);
        if (!response.IsSuccessStatusCode)
        {
            var error = await response.GetErrorMessageAsync();
            throw new Exception(error);
        }
        return await response.Content.ReadFromJsonAsync<UpdateGoodsReceiptStatusResult>() ?? new();
    }

    public async Task<List<ReceiptInspectionDto>> GetReceiptInspectionsAsync() => await _http.GetFromJsonAsync<List<ReceiptInspectionDto>>("api/ReceiptInspections") ?? new();
    public async Task<ReceiptInspectionDto> GetReceiptInspectionByIdAsync(int id) => await _http.GetFromJsonAsync<ReceiptInspectionDto>($"api/ReceiptInspections/{id}") ?? throw new Exception("Not found");
    public async Task<int> CreateReceiptInspectionAsync(CreateReceiptInspectionCommand command)
    {
        var response = await _http.PostAsJsonAsync("api/ReceiptInspections", command);
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<CreateResponse>();
        return result?.Id ?? 0;
    }

    public async Task<ProcurementSettingsDto> GetProcurementSettingsAsync() => await _http.GetFromJsonAsync<ProcurementSettingsDto>("api/ProcurementSettings") ?? new();
    public async Task UpdateProcurementSettingsAsync(UpdateProcurementSettingsCommand command) => await _http.PutAsJsonAsync("api/ProcurementSettings", command).ContinueWith(r => r.Result.EnsureSuccessStatusCode());

    public async Task<List<SupplierFollowUpDto>> GetSupplierFollowUpsAsync() => await _http.GetFromJsonAsync<List<SupplierFollowUpDto>>("api/SupplierFollowUps") ?? new();
    public async Task<SupplierFollowUpDto> GetSupplierFollowUpByIdAsync(int id) => await _http.GetFromJsonAsync<SupplierFollowUpDto>($"api/SupplierFollowUps/{id}") ?? throw new Exception("Not found");
    public async Task<int> CreateSupplierFollowUpAsync(CreateSupplierFollowUpCommand command)
    {
        var response = await _http.PostAsJsonAsync("api/SupplierFollowUps", command);
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<CreateResponse>();
        return result?.Id ?? 0;
    }
}

public class CreateResponse
{
    public int Id { get; set; }
}
