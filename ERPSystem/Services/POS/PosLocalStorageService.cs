using Microsoft.JSInterop;
using System.Collections.Generic;
using System.Threading.Tasks;
using ERPSystem.Application.POS.DTOs;
using ERPSystem.Application.POS.Commands;
using ERPSystem.Application.Accounting.Customers;

namespace ERPSystem.Services;

public class PosLocalStorageService
{
    private readonly IJSRuntime _js;
    public PosLocalStorageService(IJSRuntime js) => _js = js;

    public async Task InitializeAsync()
    {
        await _js.InvokeVoidAsync("posIndexedDB.initDb");
    }

    public async Task SaveProductsAsync(List<PosProductDto> products)
    {
        await _js.InvokeVoidAsync("posIndexedDB.saveProducts", products);
    }

    public async Task<List<PosProductDto>> GetProductsAsync()
    {
        return await _js.InvokeAsync<List<PosProductDto>>("posIndexedDB.getProducts");
    }

    public async Task SaveCustomersAsync(List<CustomerDto> customers)
    {
        await _js.InvokeVoidAsync("posIndexedDB.saveCustomers", customers);
    }

    public async Task<List<CustomerDto>> GetCustomersAsync()
    {
        return await _js.InvokeAsync<List<CustomerDto>>("posIndexedDB.getCustomers");
    }

    public async Task SaveOfflineOrderAsync(CreateOrderCommand order)
    {
        await _js.InvokeVoidAsync("posIndexedDB.saveOfflineOrder", order);
    }

    public async Task<List<CreateOrderCommand>> GetOfflineOrdersAsync()
    {
        return await _js.InvokeAsync<List<CreateOrderCommand>>("posIndexedDB.getOfflineOrders");
    }

    public async Task DeleteOfflineOrderAsync(string localId)
    {
        await _js.InvokeVoidAsync("posIndexedDB.deleteOfflineOrder", localId);
    }

    public async Task SaveSessionStateAsync(PosSessionDto session)
    {
        await _js.InvokeVoidAsync("posIndexedDB.saveSessionState", session);
    }

    public async Task<PosSessionDto?> GetSessionStateAsync()
    {
        return await _js.InvokeAsync<PosSessionDto?>("posIndexedDB.getSessionState");
    }

    public async Task ClearSessionStateAsync()
    {
        await _js.InvokeVoidAsync("posIndexedDB.clearSessionState");
    }

    public async Task ClearAllDataAsync()
    {
        await _js.InvokeVoidAsync("posIndexedDB.clearAllData");
    }
}
