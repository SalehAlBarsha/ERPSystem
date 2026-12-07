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

    // 6. إدارة العملاء المعلقين أوفلاين
    public async Task SaveOfflineCustomerAsync(ERPSystem.Application.Accounting.Customers.CreateCustomerCommand customer)
    {
        await _js.InvokeVoidAsync("posIndexedDB.saveOfflineCustomer", customer);
    }

    public async Task<List<ERPSystem.Application.Accounting.Customers.CreateCustomerCommand>> GetOfflineCustomersAsync()
    {
        return await _js.InvokeAsync<List<ERPSystem.Application.Accounting.Customers.CreateCustomerCommand>>("posIndexedDB.getOfflineCustomers");
    }

    public async Task DeleteOfflineCustomerAsync(string localId)
    {
        await _js.InvokeVoidAsync("posIndexedDB.deleteOfflineCustomer", localId);
    }

    // 7. إدارة السلال المعلقة
    public async Task SaveSuspendedCartAsync(SuspendedCart cart)
    {
        await _js.InvokeVoidAsync("posIndexedDB.saveSuspendedCart", cart);
    }

    public async Task<List<SuspendedCart>> GetSuspendedCartsAsync()
    {
        return await _js.InvokeAsync<List<SuspendedCart>>("posIndexedDB.getSuspendedCarts");
    }

    public async Task DeleteSuspendedCartAsync(string localId)
    {
        await _js.InvokeVoidAsync("posIndexedDB.deleteSuspendedCart", localId);
    }
}

public class SuspendedCartItem
{
    public int ItemId { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal UnitPrice { get; set; }
    public decimal Quantity { get; set; }
    public int UnitOfMeasureId { get; set; }
    public decimal DiscountPercentage { get; set; }
    public string? Notes { get; set; }
    public decimal LineTotal { get; set; }
    public decimal UnitCost { get; set; }
}

public class SuspendedCart
{
    public string LocalId { get; set; } = string.Empty;
    public string Notes { get; set; } = string.Empty;
    public List<SuspendedCartItem> Lines { get; set; } = new();
    public int? CustomerId { get; set; }
    public decimal DiscountValue { get; set; }
    public int DiscountType { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}
