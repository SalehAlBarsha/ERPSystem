using ERPSystem.Application.Accounting.JournalEntries.Commands;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.Services;

public static class JournalEntryValidationHelper
{
    public static async Task<(int CurrencyId, decimal ExchangeRate, int FractionDigits)> ValidateAndBuildCurrencyAsync(
        IERPDbContext context,
        int requestedCurrencyId,
        decimal requestedExchangeRate,
        CancellationToken cancellationToken)
    {
        int fractionDigits = await AccountingTreeHelper.GetCurrencyFractionDigitsAsync(context, cancellationToken);

        if (requestedCurrencyId == 0)
        {
            var baseCurr = await context.Currencies
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken);
            if (baseCurr == null)
                throw new Exception("لا توجد عملة أساسية. يرجى إضافة عملة من الإعدادات.");

            return (baseCurr.Id, baseCurr.ExchangeRate > 0 ? baseCurr.ExchangeRate : 1m, fractionDigits);
        }

        var currency = await context.Currencies
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == requestedCurrencyId, cancellationToken);
        if (currency == null)
            throw new Exception("العملة المحددة غير موجودة.");
        if (!currency.IsActive)
            throw new Exception($"العملة '{currency.Code}' غير نشطة.");

        var rate = requestedExchangeRate > 0 ? requestedExchangeRate : currency.ExchangeRate;
        if (rate <= 0)
            throw new Exception("سعر الصرف يجب أن يكون أكبر من صفر.");
        if (currency.IsBaseCurrency)
            rate = 1m;

        return (currency.Id, rate, fractionDigits);
    }

    public static async Task ValidateLinesAsync(
        IERPDbContext context,
        List<JournalEntryLineInput> lines,
        CancellationToken cancellationToken)
    {
        if (lines == null || lines.Count < 2)
            throw new Exception("القيد يجب أن يحتوي على سطرين على الأقل.");

        foreach (var line in lines)
        {
            if (line.DebitAmount < 0 || line.CreditAmount < 0)
                throw new Exception("لا يمكن إدخال مبالغ سالبة في سطور القيد.");
            if (line.DebitAmount > 0 && line.CreditAmount > 0)
                throw new Exception("كل سطر يجب أن يكون إما مدين أو دائن وليس الاثنين معاً.");
            if (line.DebitAmount == 0 && line.CreditAmount == 0)
                throw new Exception("كل سطر يجب أن يحتوي على مبلغ مدين أو دائن أكبر من صفر.");
            if (line.CustomerId.HasValue && line.VendorId.HasValue)
                throw new Exception("لا يمكن ربط السطر بعميل ومورد في نفس الوقت.");
        }

        var totalDebit = lines.Sum(l => l.DebitAmount);
        var totalCredit = lines.Sum(l => l.CreditAmount);
        if (totalDebit != totalCredit)
            throw new Exception($"القيد غير متوازن. إجمالي المدين ({totalDebit:N2}) لا يساوي إجمالي الدائن ({totalCredit:N2}).");

        if (totalDebit <= 0)
            throw new Exception("إجمالي القيد يجب أن يكون أكبر من صفر.");

        // Accounts validation
        var accountIds = lines.Select(l => l.AccountId).Distinct().ToList();
        var accounts = await context.Accounts
            .AsNoTracking()
            .Where(a => accountIds.Contains(a.Id))
            .ToListAsync(cancellationToken);

        if (accounts.Count != accountIds.Count)
            throw new Exception("يوجد حساب غير موجود في دليل الحسابات.");

        var summaryAccounts = accounts.Where(a => a.IsSummary).ToList();
        if (summaryAccounts.Any())
            throw new Exception($"لا يمكن الترحيل على حساب تجميعي: {string.Join(", ", summaryAccounts.Select(a => a.AccountNameAr))}");

        var inactiveAccounts = accounts.Where(a => !a.IsActive).ToList();
        if (inactiveAccounts.Any())
            throw new Exception($"لا يمكن الترحيل على حساب غير نشط: {string.Join(", ", inactiveAccounts.Select(a => a.AccountNameAr))}");

        // Cost centers validation
        var costCenterIds = lines.Where(l => l.CostCenterId.HasValue).Select(l => l.CostCenterId!.Value).Distinct().ToList();
        if (costCenterIds.Any())
        {
            var costCenters = await context.CostCenters
                .AsNoTracking()
                .Where(c => costCenterIds.Contains(c.Id))
                .ToListAsync(cancellationToken);

            if (costCenters.Count != costCenterIds.Count)
                throw new Exception("يوجد مركز تكلفة غير موجود.");

            var inactiveCC = costCenters.Where(c => !c.IsActive).ToList();
            if (inactiveCC.Any())
                throw new Exception($"مركز التكلفة غير نشط: {string.Join(", ", inactiveCC.Select(c => c.NameAr))}");

            var parentCCIds = await context.CostCenters
                .AsNoTracking()
                .Where(c => c.ParentId.HasValue && costCenterIds.Contains(c.ParentId.Value))
                .Select(c => c.ParentId!.Value)
                .Distinct()
                .ToListAsync(cancellationToken);

            if (parentCCIds.Any())
            {
                var parents = costCenters.Where(c => parentCCIds.Contains(c.Id)).ToList();
                throw new Exception($"لا يمكن الترحيل على مركز تكلفة رئيسي: {string.Join(", ", parents.Select(c => c.NameAr))}");
            }
        }

        // Customers & Vendors existence and active check
        var customerIds = lines.Where(l => l.CustomerId.HasValue).Select(l => l.CustomerId!.Value).Distinct().ToList();
        if (customerIds.Any())
        {
            var customers = await context.Customers
                .AsNoTracking()
                .Where(c => customerIds.Contains(c.Id))
                .ToListAsync(cancellationToken);
            if (customers.Count != customerIds.Count)
                throw new Exception("يوجد عميل غير موجود.");
            var inactiveCustomers = customers.Where(c => !c.IsActive).ToList();
            if (inactiveCustomers.Any())
                throw new Exception($"العميل غير نشط: {string.Join(", ", inactiveCustomers.Select(c => c.NameAr))}");
        }

        var vendorIds = lines.Where(l => l.VendorId.HasValue).Select(l => l.VendorId!.Value).Distinct().ToList();
        if (vendorIds.Any())
        {
            var vendors = await context.Vendors
                .AsNoTracking()
                .Where(v => vendorIds.Contains(v.Id))
                .ToListAsync(cancellationToken);
            if (vendors.Count != vendorIds.Count)
                throw new Exception("يوجد مورد غير موجود.");
            var inactiveVendors = vendors.Where(v => !v.IsActive).ToList();
            if (inactiveVendors.Any())
                throw new Exception($"المورد غير نشط: {string.Join(", ", inactiveVendors.Select(v => v.NameAr))}");
        }
    }

    public static List<JournalEntryLine> BuildBalancedLines(
        List<JournalEntryLineInput> inputs,
        decimal exchangeRate,
        int fractionDigits,
        int? journalEntryId = null)
    {
        var result = inputs.Select((l, index) => new JournalEntryLine
        {
            JournalEntryId = journalEntryId ?? 0,
            AccountId = l.AccountId,
            DebitAmount = l.DebitAmount,
            CreditAmount = l.CreditAmount,
            BaseDebitAmount = Math.Round(l.DebitAmount * exchangeRate, fractionDigits, MidpointRounding.AwayFromZero),
            BaseCreditAmount = Math.Round(l.CreditAmount * exchangeRate, fractionDigits, MidpointRounding.AwayFromZero),
            Description = l.Description,
            LineOrder = index + 1,
            CostCenterId = l.CostCenterId,
            CustomerId = l.CustomerId,
            VendorId = l.VendorId
        }).ToList();

        // Ensure BaseDebit == BaseCredit after per-line rounding
        var baseDebitSum = result.Sum(l => l.BaseDebitAmount);
        var baseCreditSum = result.Sum(l => l.BaseCreditAmount);
        var diff = baseDebitSum - baseCreditSum;
        if (diff != 0)
        {
            var lastCredit = result.LastOrDefault(l => l.BaseCreditAmount > 0);
            if (lastCredit != null && lastCredit.BaseCreditAmount + diff > 0)
            {
                lastCredit.BaseCreditAmount += diff;
            }
            else
            {
                var lastDebit = result.LastOrDefault(l => l.BaseDebitAmount > 0);
                if (lastDebit != null && lastDebit.BaseDebitAmount - diff > 0)
                    lastDebit.BaseDebitAmount -= diff;
            }
        }

        return result;
    }
}
