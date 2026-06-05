using Microsoft.JSInterop;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ERPSystem.Application.POS.Commands;
using ERPSystem.Application.POS.DTOs;

namespace ERPSystem.Services;

public class PosSyncService
{
    private readonly IJSRuntime _js;
    private readonly PosLocalStorageService _localStorage;
    private readonly PosApiService _api;

    public bool IsOnline { get; private set; } = true;

    // أحداث لتنبيه الواجهات عند تغير الاتصال أو مزامنة فاتورة
    public event Action<bool>? ConnectionChanged;
    public event Action<string, bool, string?>? OrderSynced; // LocalId, Success, ErrorMessage
    public event Action? CatalogRefreshRequested;

    public void RequestCatalogRefresh()
    {
        CatalogRefreshRequested?.Invoke();
    }

    public PosSyncService(IJSRuntime js, PosLocalStorageService localStorage, PosApiService api)
    {
        _js = js;
        _localStorage = localStorage;
        _api = api;
    }

    // تهيئة مستمع حالة الاتصال وتمرير المرجع للـ JS
    public async Task InitializeAsync()
    {
        IsOnline = await _js.InvokeAsync<bool>("posSync.isOnline");
        var dotNetHelper = DotNetObjectReference.Create(this);
        await _js.InvokeVoidAsync("posSync.registerConnectionChangeCallback", dotNetHelper);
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
    }

    // مزامنة الفواتير المخزنة محلياً بالدُفعة الواحدة (Bulk Sync)
    public async Task SyncOfflineOrdersAsync()
    {
        try
        {
            var offlineOrders = await _localStorage.GetOfflineOrdersAsync();
            if (offlineOrders == null || !offlineOrders.Any()) return;

            // تجميع الفواتير حسب رقم الجلسة / الوردية لأن المزامنة تتم لكل وردية على حدة
            var groupedOrders = offlineOrders.GroupBy(o => o.SessionId);

            foreach (var group in groupedOrders)
            {
                var sessionId = group.Key;

                var syncCommand = new SyncOfflineOrdersCommand
                {
                    SessionId = sessionId,
                    Orders = group.Select(o => new CreatePosOrderRequest
                    {
                        LocalId = o.LocalId,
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
    }
}
