using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using ERPSystem.Application.POS.DTOs;
using ERPSystem.Application.POS.Commands;
using ERPSystem.Application.POS.Queries;
using ERPSystem.Application.Accounting.Customers;
using ERPSystem.Application.Inventory.PriceLists.DTOs;
using ERPSystem.Application.Accounting.PaymentMethods.DTOs;
using ERPSystem.Application.Inventory.PriceLists.Commands;
using ERPSystem.Application.Inventory.PriceLists.Queries;
using ERPSystem.Application.System.DTOs;
using ERPSystem.Application.System.Commands;

namespace ERPSystem.Services;

public class PosApiService
{
    private readonly HttpClient _http;
    public PosApiService(HttpClient http) => _http = http;

    // --- الفروع (Branches) ---
    public async Task<List<BranchDto>> GetBranchesAsync(bool onlyActive = true)
    {
        return await _http.GetFromJsonAsync<List<BranchDto>>($"api/branches?onlyActive={onlyActive}") 
            ?? new List<BranchDto>();
    }

    public async Task<BranchDto?> GetBranchByIdAsync(int id)
    {
        return await _http.GetFromJsonAsync<BranchDto>($"api/branches/{id}");
    }

    public async Task<int> CreateBranchAsync(CreateBranchCommand command)
    {
        var response = await _http.PostAsJsonAsync("api/branches", command);
        await EnsureSuccessAsync(response);
        var result = await response.Content.ReadFromJsonAsync<CreateResult>();
        return result?.Id ?? 0;
    }

    public async Task<bool> UpdateBranchAsync(int id, UpdateBranchCommand command)
    {
        var response = await _http.PutAsJsonAsync($"api/branches/{id}", command);
        await EnsureSuccessAsync(response);
        var result = await response.Content.ReadFromJsonAsync<SuccessResponse>();
        return result?.Success ?? false;
    }

    public async Task<bool> DeleteBranchAsync(int id)
    {
        var response = await _http.DeleteAsync($"api/branches/{id}");
        await EnsureSuccessAsync(response);
        var result = await response.Content.ReadFromJsonAsync<SuccessResponse>();
        return result?.Success ?? false;
    }

    // --- إعدادات نقاط البيع (PosConfigs) ---
    public async Task<List<PosConfigDto>> GetConfigsAsync(bool onlyActive = true)
    {
        return await _http.GetFromJsonAsync<List<PosConfigDto>>($"api/PosConfigs?onlyActive={onlyActive}") 
            ?? new List<PosConfigDto>();
    }

    public async Task<PosConfigDto?> GetConfigByIdAsync(int id)
    {
        return await _http.GetFromJsonAsync<PosConfigDto>($"api/PosConfigs/{id}");
    }

    // --- إدارة الورديات والجلسات (PosSessions) ---
    public async Task<PosSessionDto?> GetActiveSessionAsync(int configId)
    {
        try
        {
            return await _http.GetFromJsonAsync<PosSessionDto>($"api/PosSessions/active/{configId}");
        }
        catch
        {
            return null; // عدم وجود جلسة نشطة
        }
    }

    public async Task<PosSessionSummaryDto?> GetSessionSummaryAsync(int sessionId)
    {
        return await _http.GetFromJsonAsync<PosSessionSummaryDto>($"api/PosSessions/{sessionId}/summary");
    }

    public async Task<int> OpenSessionAsync(OpenSessionCommand command)
    {
        var response = await _http.PostAsJsonAsync("api/PosSessions/open", command);
        await EnsureSuccessAsync(response);
        var result = await response.Content.ReadFromJsonAsync<OpenSessionResponse>();
        return result?.SessionId ?? 0;
    }

    public async Task<bool> SoftCloseSessionAsync(int sessionId, SoftCloseSessionCommand command)
    {
        var response = await _http.PostAsJsonAsync($"api/PosSessions/{sessionId}/soft-close", command);
        await EnsureSuccessAsync(response);
        var result = await response.Content.ReadFromJsonAsync<SuccessResponse>();
        return result?.Success ?? false;
    }

    public async Task<bool> HardCloseSessionAsync(int sessionId)
    {
        var response = await _http.PostAsJsonAsync($"api/PosSessions/{sessionId}/hard-close", new { });
        await EnsureSuccessAsync(response);
        var result = await response.Content.ReadFromJsonAsync<SuccessResponse>();
        return result?.Success ?? false;
    }

    public async Task<bool> ReopenSessionAsync(int sessionId)
    {
        var response = await _http.PostAsJsonAsync($"api/PosSessions/{sessionId}/reopen", new { });
        await EnsureSuccessAsync(response);
        var result = await response.Content.ReadFromJsonAsync<SuccessResponse>();
        return result?.Success ?? false;
    }

    public async Task<bool> RevertHardCloseSessionAsync(int sessionId)
    {
        var response = await _http.PostAsJsonAsync($"api/PosSessions/{sessionId}/revert-hard-close", new { });
        await EnsureSuccessAsync(response);
        var result = await response.Content.ReadFromJsonAsync<SuccessResponse>();
        return result?.Success ?? false;
    }

    // --- إدارة المبيعات والفواتير (PosOrders) ---
    public async Task<PosDashboardDto?> GetPosDashboardAsync(DateTime? date = null)
    {
        var url = "api/PosOrders/dashboard";
        if (date.HasValue)
        {
            url += $"?date={date.Value.ToString("yyyy-MM-dd")}";
        }
        return await _http.GetFromJsonAsync<PosDashboardDto>(url);
    }

    public async Task<PosOrderDto?> CreateOrderAsync(CreateOrderCommand command)
    {
        var response = await _http.PostAsJsonAsync("api/PosOrders", command);
        await EnsureSuccessAsync(response);
        return await response.Content.ReadFromJsonAsync<PosOrderDto>();
    }

    public async Task<PosOrderDto?> CreateRefundOrderAsync(CreateRefundOrderCommand command)
    {
        var response = await _http.PostAsJsonAsync("api/PosOrders/refund", command);
        await EnsureSuccessAsync(response);
        return await response.Content.ReadFromJsonAsync<PosOrderDto>();
    }

    public async Task<List<PosOrderDto>> GetSessionOrdersAsync(int sessionId)
    {
        return await _http.GetFromJsonAsync<List<PosOrderDto>>($"api/PosOrders/session/{sessionId}") 
            ?? new List<PosOrderDto>();
    }

    public async Task<PosOrderDto?> GetOrderByIdAsync(int id)
    {
        try
        {
            return await _http.GetFromJsonAsync<PosOrderDto>($"api/PosOrders/{id}");
        }
        catch
        {
            return null;
        }
    }

    public async Task<PosOrderDto?> GetOrderByNumberAsync(string orderNumber)
    {
        try
        {
            return await _http.GetFromJsonAsync<PosOrderDto>($"api/PosOrders/number/{Uri.EscapeDataString(orderNumber)}");
        }
        catch
        {
            return null;
        }
    }

    public async Task<List<PosOrderDto>> SearchOrdersAsync(SearchOrdersQuery query)
    {
        try
        {
            var url = $"api/PosOrders/search?searchTerm={Uri.EscapeDataString(query.SearchTerm ?? "")}";
            if (query.BranchId.HasValue) url += $"&branchId={query.BranchId}";
            if (query.PosConfigId.HasValue) url += $"&posConfigId={query.PosConfigId}";
            if (query.SessionId.HasValue) url += $"&sessionId={query.SessionId}";
            if (query.CustomerId.HasValue) url += $"&customerId={query.CustomerId}";
            if (query.FromDate.HasValue) url += $"&fromDate={query.FromDate.Value.ToString("yyyy-MM-dd")}";
            if (query.ToDate.HasValue) url += $"&toDate={query.ToDate.Value.ToString("yyyy-MM-dd")}";
            if (query.Status.HasValue) url += $"&status={query.Status}";
            if (query.Type.HasValue) url += $"&type={query.Type}";
            if (query.DisableLimit) url += $"&disableLimit={query.DisableLimit}";

            return await _http.GetFromJsonAsync<List<PosOrderDto>>(url) ?? new List<PosOrderDto>();
        }
        catch
        {
            return new List<PosOrderDto>();
        }
    }

    // --- حركات الخزينة والتحصيل (PosCash) ---
    public async Task<PosCashMovementDto?> RecordCashMovementAsync(RecordCashMovementCommand command)
    {
        var response = await _http.PostAsJsonAsync("api/PosCash/movement", command);
        await EnsureSuccessAsync(response);
        return await response.Content.ReadFromJsonAsync<PosCashMovementDto>();
    }

    public async Task<PosCashMovementDto?> RecordCashDropAsync(RecordCashDropCommand command)
    {
        var response = await _http.PostAsJsonAsync("api/PosCash/drop", command);
        await EnsureSuccessAsync(response);
        return await response.Content.ReadFromJsonAsync<PosCashMovementDto>();
    }

    public async Task<bool> CollectDebtAsync(CollectDebtCommand command)
    {
        var response = await _http.PostAsJsonAsync("api/PosCash/collect-debt", command);
        await EnsureSuccessAsync(response);
        var result = await response.Content.ReadFromJsonAsync<SuccessResponse>();
        return result?.Success ?? false;
    }

    // --- المزامنة والكتالوج والعملاء (PosSync) ---
    public async Task<List<PosProductDto>> GetCatalogAsync(int configId)
    {
        return await _http.GetFromJsonAsync<List<PosProductDto>>($"api/PosSync/catalog/{configId}") 
            ?? new List<PosProductDto>();
    }

    public async Task<List<CustomerDto>> GetCustomersAsync()
    {
        return await _http.GetFromJsonAsync<List<CustomerDto>>("api/PosSync/customers") 
            ?? new List<CustomerDto>();
    }

    public async Task<List<PosOrderSyncResult>> SyncOrdersAsync(SyncOfflineOrdersCommand command)
    {
        var response = await _http.PostAsJsonAsync("api/PosSync/sync-orders", command);
        await EnsureSuccessAsync(response);
        return await response.Content.ReadFromJsonAsync<List<PosOrderSyncResult>>() 
            ?? new List<PosOrderSyncResult>();
    }

    // --- طرق الدفع وقوائم الأسعار ---
    public async Task<List<PaymentMethodDto>> GetPaymentMethodsAsync(bool onlyActive = true)
    {
        return await _http.GetFromJsonAsync<List<PaymentMethodDto>>($"api/PaymentMethods?onlyActive={onlyActive}") 
            ?? new List<PaymentMethodDto>();
    }

    public async Task<List<PriceListDto>> GetPriceListsAsync(bool onlyActive = true)
    {
        return await _http.GetFromJsonAsync<List<PriceListDto>>($"api/inventory/price-lists?onlyActive={onlyActive}") 
            ?? new List<PriceListDto>();
    }

    public async Task<PriceListDto?> GetPriceListByIdAsync(int id)
    {
        return await _http.GetFromJsonAsync<PriceListDto>($"api/inventory/price-lists/{id}");
    }

    public async Task<List<PriceListItemComponentDto>> GetPriceListItemComponentsAsync(int priceListId, int itemId)
    {
        return await _http.GetFromJsonAsync<List<PriceListItemComponentDto>>($"api/inventory/price-lists/{priceListId}/items/{itemId}/components")
            ?? new List<PriceListItemComponentDto>();
    }

    public async Task<bool> SavePriceListItemComponentsAsync(int priceListId, int itemId, List<PriceListItemComponentInputDto> components)
    {
        var response = await _http.PostAsJsonAsync($"api/inventory/price-lists/{priceListId}/items/{itemId}/components", components);
        await EnsureSuccessAsync(response);
        return await response.Content.ReadFromJsonAsync<bool>();
    }

    public async Task<int> CreatePriceListAsync(CreatePriceListCommand command)
    {
        var response = await _http.PostAsJsonAsync("api/inventory/price-lists", command);
        await EnsureSuccessAsync(response);
        var result = await response.Content.ReadFromJsonAsync<CreateResult>();
        return result?.Id ?? 0;
    }

    public async Task<bool> UpdatePriceListAsync(int id, UpdatePriceListCommand command)
    {
        var response = await _http.PutAsJsonAsync($"api/inventory/price-lists/{id}", command);
        await EnsureSuccessAsync(response);
        var result = await response.Content.ReadFromJsonAsync<SuccessResponse>();
        return result?.Success ?? false;
    }

    public async Task<bool> SetPriceListItemsAsync(int id, List<PriceListItemDto> items)
    {
        var response = await _http.PostAsJsonAsync($"api/inventory/price-lists/{id}/items", items);
        await EnsureSuccessAsync(response);
        var result = await response.Content.ReadFromJsonAsync<SuccessResponse>();
        return result?.Success ?? false;
    }

    public async Task<bool> DeletePriceListAsync(int id)
    {
        var response = await _http.DeleteAsync($"api/inventory/price-lists/{id}");
        await EnsureSuccessAsync(response);
        var result = await response.Content.ReadFromJsonAsync<SuccessResponse>();
        return result?.Success ?? false;
    }
    private async Task EnsureSuccessAsync(HttpResponseMessage response)
    {
        if (!response.IsSuccessStatusCode)
        {
            var errorMsg = await response.GetErrorMessageAsync();
            throw new Exception(errorMsg);
        }
    }
}

// كائنات الاستجابة المساعدة
internal class OpenSessionResponse { public int SessionId { get; set; } }
internal class SuccessResponse { public bool Success { get; set; } }
internal class CreateResult { public int Id { get; set; } }
