using ERPSystem.Domain.System.Entities;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;

namespace ERPSystem.Services;

public static class DockAppCatalog
{
    public static readonly IReadOnlyDictionary<string, string> AllApps = new Dictionary<string, string>
    {
        { "Sales", "المبيعات (POS)" },
        { "Accounting", "المحاسبة" },
        { "Finance", "المالية" },
        { "Inventory", "المخزون" },
        { "Procurement", "المشتريات" },
        { "Reports", "التقارير" },
        { "Employees", "الموظفين" },
        { "Attendance", "الحضور والانصراف" },
        { "Payroll", "المرتبات" },
        { "Settings", "الإعدادات" }
    };

    public static readonly string DefaultOrderCsv =
        "Sales,Accounting,Finance,Inventory,Procurement,Reports,Employees,Attendance,Payroll,Settings";

    public static string GetAppName(string key) =>
        AllApps.TryGetValue(key, out var name) ? name : key;
}

public class SystemSettingsStateService
{
    private readonly HttpClient _http;
    private bool _loaded;

    public event Action? OnChanged;

    public string CompanyNameAr { get; private set; } = "نظام إدارة الموارد المؤسسية (ERP)";
    public string CompanyNameEn { get; private set; } = "ERP System";
    public string LogoUrl { get; private set; } = string.Empty;
    public string TaxNumber { get; private set; } = string.Empty;
    public string CRNumber { get; private set; } = string.Empty;
    public bool EnableTax { get; private set; } = true;
    public string DefaultCurrency { get; private set; } = "LYD";
    public int CurrencyFractionDigits { get; private set; } = 3;
    public string ReportHeader { get; private set; } = string.Empty;
    public string ReportFooter { get; private set; } = string.Empty;
    public string InventoryReconciliationScope { get; private set; } = "All";
    public List<string> DockAppsOrder { get; private set; } =
        DockAppCatalog.DefaultOrderCsv.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList();

    public string ResolvedLogoUrl => ResolveLogoUrl(LogoUrl);

    public SystemSettingsStateService(HttpClient http)
    {
        _http = http;
    }

    public string ResolveLogoUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return string.Empty;

        if (Uri.TryCreate(url, UriKind.Absolute, out _))
            return url;

        if (_http.BaseAddress != null)
            return new Uri(_http.BaseAddress, url.TrimStart('/')).ToString();

        return "/" + url.TrimStart('/');
    }

    public async Task EnsureLoadedAsync(bool forceRefresh = false)
    {
        if (_loaded && !forceRefresh)
            return;

        try
        {
            var settings = await _http.GetFromJsonAsync<List<SystemSetting>>("api/SystemSettings/runtime");
            if (settings != null)
            {
                ApplySettings(settings);
                _loaded = true;
                OnChanged?.Invoke();
                return;
            }
        }
        catch
        {
            // Fallback to public settings if user is unauthenticated
        }

        await LoadPublicAsync();
    }

    public async Task LoadPublicAsync()
    {
        try
        {
            var settings = await _http.GetFromJsonAsync<List<SystemSetting>>("api/SystemSettings/public");
            if (settings != null)
            {
                ApplySettings(settings);
                OnChanged?.Invoke();
            }
        }
        catch
        {
            // Keep safe defaults
        }
    }

    public Task RefreshAsync() => EnsureLoadedAsync(forceRefresh: true);

    private void ApplySettings(List<SystemSetting> settings)
    {
        var dict = settings
            .GroupBy(s => s.Key, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().Value, StringComparer.OrdinalIgnoreCase);

        if (dict.TryGetValue("CompanyNameAr", out var nameAr) && !string.IsNullOrWhiteSpace(nameAr))
            CompanyNameAr = nameAr;

        if (dict.TryGetValue("CompanyNameEn", out var nameEn) && !string.IsNullOrWhiteSpace(nameEn))
            CompanyNameEn = nameEn;

        if (dict.TryGetValue("LogoUrl", out var logo))
            LogoUrl = logo ?? string.Empty;

        if (dict.TryGetValue("TaxNumber", out var taxNum))
            TaxNumber = taxNum ?? string.Empty;

        if (dict.TryGetValue("CRNumber", out var crNum))
            CRNumber = crNum ?? string.Empty;

        if (dict.TryGetValue("EnableTax", out var enableTax))
            EnableTax = enableTax == "true";

        if (dict.TryGetValue("DefaultCurrency", out var cur) && !string.IsNullOrWhiteSpace(cur))
            DefaultCurrency = cur;

        if (dict.TryGetValue("CurrencyFractionDigits", out var digitsStr) &&
            int.TryParse(digitsStr, out var digits) && digits >= 0 && digits <= 4)
        {
            CurrencyFractionDigits = digits;
            ApplyCultureFractionDigits(digits);
        }

        if (dict.TryGetValue("ReportHeader", out var header))
            ReportHeader = header ?? string.Empty;

        if (dict.TryGetValue("ReportFooter", out var footer))
            ReportFooter = footer ?? string.Empty;

        if (dict.TryGetValue("InventoryReconciliationScope", out var scope) && !string.IsNullOrWhiteSpace(scope))
            InventoryReconciliationScope = scope;

        if (dict.TryGetValue("Dock_Apps_Order", out var orderStr) && !string.IsNullOrWhiteSpace(orderStr))
            DockAppsOrder = orderStr.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList();
    }

    private static void ApplyCultureFractionDigits(int digits)
    {
        try
        {
            var culture = (CultureInfo)CultureInfo.CurrentCulture.Clone();
            culture.NumberFormat.CurrencyDecimalDigits = digits;
            culture.NumberFormat.NumberDecimalDigits = digits;
            CultureInfo.DefaultThreadCurrentCulture = culture;
            CultureInfo.DefaultThreadCurrentUICulture = culture;
            System.Threading.Thread.CurrentThread.CurrentCulture = culture;
            System.Threading.Thread.CurrentThread.CurrentUICulture = culture;
        }
        catch { }
    }
}
