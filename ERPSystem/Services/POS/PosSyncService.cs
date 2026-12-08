using Microsoft.JSInterop;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;
using ERPSystem.Application.POS.Commands;
using ERPSystem.Application.POS.DTOs;

namespace ERPSystem.Services;

public class PosSyncService : IAsyncDisposable
{
    private readonly IJSRuntime _js;
    private readonly PosLocalStorageService _localStorage;
    private readonly PosApiService _api;
    private readonly HttpClient _http;
    private readonly SemaphoreSlim _syncLock = new(1, 1);
    private DotNetObjectReference<PosSyncService>? _dotNetRef;

    public bool IsOnline { get; private set; } = true;
    public int PendingOrdersCount { get; private set; }

    // أحداث لتنبيه الواجهات عند تغير الاتصال أو مزامنة فاتورة
    public event Action<bool>? ConnectionChanged;
    public event Action<string, bool, string?>? OrderSynced; // LocalId, Success, ErrorMessage
    public event Action? CatalogRefreshRequested;
    public event Action<int>? PendingCountChanged;

    public void RequestCatalogRefresh()
    {
        CatalogRefreshRequested?.Invoke();
    }

    public PosSyncService(IJSRuntime js, PosLocalStorageService localStorage, PosApiService api, HttpClient http)
    {
        _js = js;
        _localStorage = localStorage;
        _api = api;
        _http = http;
    }

    // تهيئة مستمع حالة الاتصال وتمرير المرجع للـ JS
    public async Task InitializeAsync()
    {
        IsOnline = await _js.InvokeAsync<bool>("posSync.isOnline");
        _dotNetRef?.Dispose();
        _dotNetRef = DotNetObjectReference.Create(this);
        await _js.InvokeVoidAsync("posSync.registerConnectionChangeCallback", _dotNetRef);
        await UpdatePendingCountAsync();
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            await _js.InvokeVoidAsync("posSync.cleanupConnectionChangeCallback");
        }
        catch
        {
            // Ignore JS interop failures during circuit teardown
        }

        _dotNetRef?.Dispose();
        _dotNetRef = null;
        _syncLock.Dispose();
    }

    // ميثود يتم استدعاؤها من طرف JavaScript عند تغير حالة الاتصال بالشبكة
    [JSInvokable]
    public async Task OnConnectionChanged(bool isOnline)
    {
        IsOnline = isOnline;
        ConnectionChanged?.Invoke(isOnline);

        if (isOnline)
        {
            // عند عودة الاتصال، نقوم بمزامنة الفواتير المعلقة في الخلفية تلقائياً
            await SyncOfflineOrdersAsync();
        }
        await UpdatePendingCountAsync();
    }

    public async Task UpdatePendingCountAsync()
    {
        try
        {
            var orders = await _localStorage.GetOfflineOrdersAsync();
            var customers = await _localStorage.GetOfflineCustomersAsync();
            PendingOrdersCount = (orders?.Count ?? 0) + (customers?.Count ?? 0);
            PendingCountChanged?.Invoke(PendingOrdersCount);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error updating pending count: {ex.Message}");
        }
    }

    // مزامنة الفواتير المخزنة محلياً بالدُفعة الواحدة (Bulk Sync)
    public async Task SyncOfflineOrdersAsync(bool reassignToOpenSession = false)
    {
        if (!await _syncLock.WaitAsync(0))
            return;

        try
        {
            // 1. مزامنة العملاء المعلقين أوفلاين أولاً
            var offlineCustomers = await _localStorage.GetOfflineCustomersAsync();
            var customerIdMap = new Dictionary<int, int>();

            if (offlineCustomers != null && offlineCustomers.Any())
            {
                foreach (var cust in offlineCustomers)
                {
                    try
                    {
                        // استخراج المعرف المؤقت السالب
                        int tempNegativeId = 0;
                        if (cust.Code != null && cust.Code.StartsWith("TEMP_"))
                        {
                            int.TryParse(cust.Code.Replace("TEMP_", ""), out tempNegativeId);
                        }

                        // تصفير الكود لتوليده تلقائياً على السيرفر
                        cust.Code = string.Empty;

                        var apiResponse = await _http.PostAsJsonAsync("api/Customers", cust);
                        apiResponse.EnsureSuccessStatusCode();
                        var createResult = await apiResponse.Content.ReadFromJsonAsync<CustomerCreateResult>();
                        int realId = createResult?.Id ?? 0;

                        if (realId > 0 && tempNegativeId < 0)
                        {
                            customerIdMap[tempNegativeId] = realId;

                            // تحديث الكاش المحلي العام للعملاء
                            var cachedCustomers = await _localStorage.GetCustomersAsync() ?? new();
                            var tempCust = cachedCustomers.FirstOrDefault(c => c.Id == tempNegativeId);
                            if (tempCust != null)
                            {
                                tempCust.Id = realId;
                                tempCust.Code = $"C{realId:D6}";
                                await _localStorage.SaveCustomersAsync(cachedCustomers);
                            }
                        }

                        // مسح العميل من التخزين المحلي المعلق
                        await _localStorage.DeleteOfflineCustomerAsync(cust.LocalId!);
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"Failed to sync offline customer: {ex.Message}");
                    }
                }
            }

            // 2. تحديث ومزامنة الفواتير المعلقة
            var offlineOrders = await _localStorage.GetOfflineOrdersAsync();
            if (offlineOrders == null || !offlineOrders.Any())
            {
                await UpdatePendingCountAsync();
                return;
            }

            // تحديث معرف العميل (CustomerId) في الفواتير المعلقة بالمعرفات الحقيقية الجديدة
            foreach (var order in offlineOrders)
            {
                if (order.CustomerId.HasValue && customerIdMap.ContainsKey(order.CustomerId.Value))
                {
                    order.CustomerId = customerIdMap[order.CustomerId.Value];
                    await _localStorage.SaveOfflineOrderAsync(order); // حفظ التحديث محلياً
                }
            }

            // تجميع الفواتير حسب رقم الجلسة / الوردية لأن المزامنة تتم لكل وردية على حدة
            var groupedOrders = offlineOrders.GroupBy(o => o.SessionId);

            foreach (var group in groupedOrders)
            {
                var sessionId = group.Key;

                var syncCommand = new SyncOfflineOrdersCommand
                {
                    SessionId = sessionId,
                    ReassignToOpenSession = reassignToOpenSession,
                    Orders = group.Select(o => new CreatePosOrderRequest
                    {
                        LocalId = o.LocalId,
                        OrderNumber = o.OrderNumber,
                        WarehouseId = o.WarehouseId,
                        CustomerId = o.CustomerId,
                        OrderDate = o.OrderDate,
                        SubTotal = o.SubTotal,
                        DiscountAmount = o.DiscountAmount,
                        DiscountPercentage = o.DiscountPercentage,
                        TaxAmount = o.TaxAmount,
                        TotalAmount = o.TotalAmount,
                        PaidAmount = o.PaidAmount,
                        ChangeAmount = o.ChangeAmount,
                        RemainingAmount = o.RemainingAmount,
                        Type = o.Type,
                        Notes = o.Notes,
                        Lines = o.Lines,
                        Payments = o.Payments
                    }).ToList()
                };

                // إرسال الفواتير إلى السيرفر
                var results = await _api.SyncOrdersAsync(syncCommand);

                foreach (var res in results)
                {
                    if (res.Success)
                    {
                        // مسح الفاتورة الناجحة من التخزين المحلي
                        await _localStorage.DeleteOfflineOrderAsync(res.LocalId!);
                        OrderSynced?.Invoke(res.LocalId!, true, null);
                    }
                    else
                    {
                        OrderSynced?.Invoke(res.LocalId!, false, res.ErrorMessage);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error during background POS sync: {ex.Message}");
        }
        finally
        {
            await UpdatePendingCountAsync();
            _syncLock.Release();
        }
    }

    private class CustomerCreateResult { public int Id { get; set; } }
}
