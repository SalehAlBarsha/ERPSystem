using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.System.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.System.Settings.Commands;

public class UpdateSystemSettingsCommand : IRequest<bool>
{
    public Dictionary<string, string> Settings { get; set; } = new();
}

public class UpdateSystemSettingsCommandHandler : IRequestHandler<UpdateSystemSettingsCommand, bool>
{
    private static readonly HashSet<string> AccountSettingKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "DefaultCustomerAccountId",
        "DefaultVendorAccountId",
        "PayrollExpenseAccountId",
        "PayrollPayableAccountId",
        "InventoryAccountId",
        "COGSAccountId",
        "InventoryAdjustmentAccountId",
        "GoodsInTransitAccountId",
        "PurchaseReturnAccountId",
        "SalesReturnAccountId",
        "OpeningBalanceEquityAccountId",
        "POSRevenueAccountId",
        "POSTaxAccountId",
        "CashDifferenceAccountId",
        "PettyCashAccountId",
        "MainSafeAccountId",
        "BankFeesAccountId"
    };

    private readonly IERPDbContext _context;

    public UpdateSystemSettingsCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(UpdateSystemSettingsCommand request, CancellationToken cancellationToken)
    {
        if (request.Settings == null || request.Settings.Count == 0)
            return true;

        // Disallow modifying per-user dock overrides via the global settings endpoint
        var filteredSettings = request.Settings
            .Where(kv => !kv.Key.StartsWith("Dock_Apps_Order_User_", StringComparison.OrdinalIgnoreCase))
            .ToDictionary(kv => kv.Key, kv => kv.Value ?? string.Empty);

        await ValidateSettingsAsync(filteredSettings, cancellationToken);

        // Enforce single source of truth for DefaultCurrency from Currency.IsBaseCurrency when present
        var baseCurrency = await _context.Currencies
            .AsNoTracking()
            .Where(c => c.IsBaseCurrency)
            .Select(c => c.Code)
            .FirstOrDefaultAsync(cancellationToken);
        if (!string.IsNullOrWhiteSpace(baseCurrency) && filteredSettings.ContainsKey("DefaultCurrency"))
        {
            filteredSettings["DefaultCurrency"] = baseCurrency;
        }

        var keys = filteredSettings.Keys.ToList();
        var existingSettings = await _context.SystemSettings
            .Where(s => keys.Contains(s.Key))
            .ToListAsync(cancellationToken);

        var existingKeys = existingSettings.Select(s => s.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var setting in existingSettings)
        {
            if (filteredSettings.TryGetValue(setting.Key, out var newValue))
            {
                setting.Value = newValue;
                setting.Group = ResolveGroup(setting.Key);
            }
        }

        foreach (var key in keys)
        {
            if (!existingKeys.Contains(key))
            {
                _context.SystemSettings.Add(new SystemSetting
                {
                    Key = key,
                    Value = filteredSettings[key],
                    Group = ResolveGroup(key)
                });
            }
        }

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }

    private async Task ValidateSettingsAsync(Dictionary<string, string> settings, CancellationToken cancellationToken)
    {
        if (settings.TryGetValue("CurrencyFractionDigits", out var digitsRaw))
        {
            if (!int.TryParse(digitsRaw, out var digits) || digits < 0 || digits > 4)
                throw new Exception("عدد الخانات العشرية للعملة يجب أن يكون بين 0 و 4.");
        }

        if (settings.TryGetValue("HRAbsenceDeductionRate", out var rateRaw))
        {
            if (!decimal.TryParse(rateRaw, NumberStyles.Any, CultureInfo.InvariantCulture, out var rate) || rate < 0m)
                throw new Exception("عامل خصم الغياب اليومي يجب أن يكون رقماً موجباً أو صفراً.");
        }

        if (settings.TryGetValue("HRGracePeriodMinutes", out var graceRaw))
        {
            if (!int.TryParse(graceRaw, out var grace) || grace < 0 || grace > 240)
                throw new Exception("فترة السماح بالتأخير يجب أن تكون بين 0 و 240 دقيقة.");
        }

        if (settings.TryGetValue("InventoryReconciliationScope", out var scopeRaw) &&
            !string.IsNullOrWhiteSpace(scopeRaw) &&
            scopeRaw != "All" && scopeRaw != "MovedOnly")
        {
            throw new Exception("نطاق الجرد والتسوية غير صالح.");
        }

        // Validate referenced leaf accounts
        var accountIdsToValidate = new List<int>();
        foreach (var kv in settings)
        {
            if (!AccountSettingKeys.Contains(kv.Key) || string.IsNullOrWhiteSpace(kv.Value))
                continue;

            if (!int.TryParse(kv.Value, out var accId) || accId <= 0)
                throw new Exception($"معرف الحساب غير صالح للإعداد '{kv.Key}'.");

            accountIdsToValidate.Add(accId);
        }

        if (accountIdsToValidate.Count > 0)
        {
            var distinctIds = accountIdsToValidate.Distinct().ToList();
            var accounts = await _context.Accounts
                .AsNoTracking()
                .Where(a => distinctIds.Contains(a.Id))
                .Select(a => new { a.Id, a.AccountNameAr, a.IsSummary, a.IsActive })
                .ToListAsync(cancellationToken);

            foreach (var id in distinctIds)
            {
                var acc = accounts.FirstOrDefault(a => a.Id == id);
                if (acc == null)
                    throw new Exception($"الحساب المحدد (ID: {id}) غير موجود.");
                if (acc.IsSummary || !acc.IsActive)
                    throw new Exception($"الحساب '{acc.AccountNameAr}' يجب أن يكون حساباً فرعياً ونشطاً.");
            }
        }
    }

    private static string ResolveGroup(string key)
    {
        if (key is "DefaultCurrency" or "CurrencyFractionDigits" or "DefaultCustomerAccountId" or "DefaultVendorAccountId")
            return "Accounting";

        if (key is "POSRevenueAccountId" or "POSTaxAccountId" or "CashDifferenceAccountId" or "PettyCashAccountId" or "MainSafeAccountId" or "BankFeesAccountId")
            return "POS";

        if (key.StartsWith("Inventory", StringComparison.OrdinalIgnoreCase) ||
            key is "COGSAccountId" or "GoodsInTransitAccountId" or "PurchaseReturnAccountId" or "SalesReturnAccountId" or "OpeningBalanceEquityAccountId")
            return "Inventory";

        if (key.StartsWith("HR", StringComparison.OrdinalIgnoreCase) ||
            key.StartsWith("Payroll", StringComparison.OrdinalIgnoreCase))
            return "HR";

        if (key is "ReportHeader" or "ReportFooter")
            return "Printing";

        if (key is "EnableAuditLog" or "RequirePasswordComplexity")
            return "Security";

        if (key is "Dock_Apps_Order")
            return "UI";

        return "General";
    }
}
