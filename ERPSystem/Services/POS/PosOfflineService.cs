using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using ERPSystem.Application.POS.DTOs;
using ERPSystem.Application.POS.Commands;
using ERPSystem.Application.Accounting.Customers;
using ERPSystem.Domain.POS.Enums;

namespace ERPSystem.Services;

public class PosOfflineService
{
    private readonly PosApiService _api;
    private readonly PosLocalStorageService _local;
    private readonly PosSyncService _sync;

    public PosOfflineService(PosApiService api, PosLocalStorageService local, PosSyncService sync)
    {
        _api = api;
        _local = local;
        _sync = sync;
    }

    // 1. جلب كتالوج المنتجات مع دعم الكاش المحلي وتعدد المستودعات
    public async Task<List<PosProductDto>> GetProductsCatalogAsync(int configId, bool forceRefresh = false, int? warehouseId = null)
    {
        if (_sync.IsOnline && forceRefresh)
        {
            try
            {
                var catalog = await _api.GetCatalogAsync(configId, warehouseId);
                await _local.SaveProductsAsync(catalog);
                return catalog;
            }
            catch
            {
                // تجاوز الخطأ واستخدم الكاش المحلي عند فشل السيرفر
            }
        }

        var localCatalog = await _local.GetProductsAsync();
        if ((localCatalog == null || !localCatalog.Any()) && _sync.IsOnline)
        {
            try
            {
                var catalog = await _api.GetCatalogAsync(configId, warehouseId);
                await _local.SaveProductsAsync(catalog);
                return catalog;
            }
            catch
            {
                // تجاهل
            }
        }

        return localCatalog ?? new List<PosProductDto>();
    }

    // 2. جلب قائمة العملاء مع دعم الكاش المحلي
    public async Task<List<CustomerDto>> GetCustomersCatalogAsync(bool forceRefresh = false)
    {
        if (_sync.IsOnline && forceRefresh)
        {
            try
            {
                var customers = await _api.GetCustomersAsync();
                await _local.SaveCustomersAsync(customers);
                return customers;
            }
            catch
            {
                // تجاوز الخطأ واستخدم الكاش المحلي
            }
        }

        var localCustomers = await _local.GetCustomersAsync();
        if ((localCustomers == null || !localCustomers.Any()) && _sync.IsOnline)
        {
            try
            {
                var customers = await _api.GetCustomersAsync();
                await _local.SaveCustomersAsync(customers);
                return customers;
            }
            catch
            {
                // تجاهل
            }
        }

        return localCustomers ?? new List<CustomerDto>();
    }

    // 3. إرسال الفاتورة مع التبديل التلقائي للأوفلاين عند الانقطاع
    public async Task<PosOrderDto> SubmitOrderAsync(CreateOrderCommand command)
    {
        if (string.IsNullOrEmpty(command.LocalId))
        {
            command.LocalId = Guid.NewGuid().ToString();
        }

        if (_sync.IsOnline)
        {
            try
            {
                var dto = await _api.CreateOrderAsync(command);
                if (dto != null) return dto;
            }
            catch (PosApiException apiEx) when ((int)apiEx.StatusCode >= 400 && (int)apiEx.StatusCode < 500)
            {
                // أخطاء التحقق ومنطق الأعمال والصلاحيات (4xx) يجب إظهارها للكاشير فوراً وعدم حفظها كأوفلاين
                throw;
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException || (ex is PosApiException pe && (int)pe.StatusCode >= 500))
            {
                Console.WriteLine($"Network/Server unreachable. Falling back to offline. Error: {ex.Message}");
            }
        }

        // أوفلاين: حفظ محلي في IndexedDB وإرجاع فاتورة وهمية مكتملة للواجهة لتطبع وتمرر العميل
        await _local.SaveOfflineOrderAsync(command);

        // تحديث كتالوج المنتجات المخزن محلياً في IndexedDB ليعكس سحب الكميات
        try
        {
            var localCatalog = await _local.GetProductsAsync();
            if (localCatalog != null && localCatalog.Any())
            {
                bool updated = false;
                foreach (var line in command.Lines)
                {
                    var prod = localCatalog.FirstOrDefault(p => p.Id == line.ItemId);
                    if (prod != null && prod.TrackInventory)
                    {
                        prod.AvailableQuantity = Math.Max(0m, prod.AvailableQuantity - line.Quantity);
                        updated = true;
                    }
                }
                if (updated)
                {
                    await _local.SaveProductsAsync(localCatalog);
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Failed to update local catalog stock: {ex.Message}");
        }

        // محاكاة كائن PosOrderDto لتسهيل الطباعة والاستلام بالكاشير
        return new PosOrderDto
        {
            Id = 0, // 0 يعني مخزنة محلياً أوفلاين
            OrderNumber = string.IsNullOrEmpty(command.OrderNumber) ? $"ORD-{command.SessionId}-{Guid.NewGuid().ToString().Substring(0,4)}" : command.OrderNumber,
            SessionId = command.SessionId,
            OrderDate = command.OrderDate == default ? DateTime.Now : command.OrderDate,
            SubTotal = command.SubTotal,
            DiscountAmount = command.DiscountAmount,
            DiscountPercentage = command.DiscountPercentage,
            TaxableAmount = command.SubTotal - command.DiscountAmount,
            TaxAmount = command.TaxAmount,
            TotalAmount = command.TotalAmount,
            PaidAmount = command.PaidAmount,
            ChangeAmount = command.ChangeAmount,
            RemainingAmount = command.RemainingAmount,
            Status = PosOrderStatus.Completed,
            Type = command.Type,
            LocalId = command.LocalId,
            IsSynced = false,
            Notes = command.Notes,
            Lines = command.Lines.Select((l, idx) => new PosOrderLineDto
            {
                Id = 0,
                ItemId = l.ItemId,
                ItemNameAr = l.ItemNameAr,
                ItemBarcode = l.ItemBarcode,
                Quantity = l.Quantity,
                UnitOfMeasureId = l.UnitOfMeasureId,
                UnitPrice = l.UnitPrice,
                UnitCost = l.UnitCost,
                DiscountPercentage = l.DiscountPercentage,
                DiscountAmount = l.DiscountAmount,
                TaxAmount = l.TaxAmount,
                LineTotal = l.LineTotal,
                LineOrder = l.LineOrder > 0 ? l.LineOrder : idx + 1,
                Notes = l.Notes
            }).ToList(),
            Payments = command.Payments.Select(p => new PosPaymentDto
            {
                Id = 0,
                PaymentMethodId = p.PaymentMethodId,
                Amount = p.Amount,
                Reference = p.Reference,
                Type = p.Type,
                Notes = p.Notes,
                PaymentDate = DateTime.Now
            }).ToList()
        };
    }

    // 4. إرسال المرتجع (يتطلب أونلاين فقط للتدقيق)
    public async Task<PosOrderDto> SubmitRefundOrderAsync(CreateRefundOrderCommand command)
    {
        if (!_sync.IsOnline)
        {
            throw new InvalidOperationException("عمليات إرجاع الفواتير تتطلب اتصالاً نشطاً بالشبكة للتحقق من الفاتورة الأصلية ومطابقتها.");
        }

        var result = await _api.CreateRefundOrderAsync(command);
        return result ?? throw new Exception("فشل السيرفر في تنفيذ عملية المرتجع.");
    }
}
