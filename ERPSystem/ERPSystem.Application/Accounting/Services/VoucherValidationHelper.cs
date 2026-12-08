using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.Services;

public record VoucherLineInput(
    int AccountId,
    int? CustomerId,
    int? VendorId,
    int? CostCenterId,
    decimal Amount,
    string Description);

public static class VoucherValidationHelper
{
    public static async Task<(int EffectiveJeAccountId, CheckStatus CheckStatus)> ValidateVoucherAndResolveAccountAsync(
        IERPDbContext context,
        ICurrentUserService? currentUser,
        VoucherType voucherType,
        PaymentMethod paymentMethod,
        int requestedAccountId,
        int? safeId,
        int? bankId,
        string? checkNumber,
        DateTime? checkDate,
        string? checkBankName,
        decimal totalAmount,
        List<VoucherLineInput> lines,
        CancellationToken cancellationToken)
    {
        if (totalAmount <= 0)
            throw new Exception("إجمالي مبلغ السند يجب أن يكون أكبر من صفر.");

        if (lines == null || !lines.Any())
            throw new Exception("يجب إضافة سطر واحد على الأقل للسند.");

        foreach (var l in lines)
        {
            if (l.Amount <= 0)
                throw new Exception("مبلغ كل سطر في السند يجب أن يكون أكبر من صفر.");
            if (l.CustomerId.HasValue && l.VendorId.HasValue)
                throw new Exception("لا يمكن ربط سطر السند بعميل ومورد في نفس الوقت.");
        }

        if (lines.Sum(l => l.Amount) != totalAmount)
            throw new Exception("مجموع المبالغ في الأسطر لا يساوي إجمالي مبلغ السند.");

        var settings = await context.AccountingSettings.AsNoTracking().FirstOrDefaultAsync(cancellationToken);
        bool useCheckLifecycle = settings?.UseCheckLifecycle ?? true;

        bool enforceRls = currentUser != null && !currentUser.IsSystemAdmin && !string.IsNullOrEmpty(currentUser.UserId);
        int headerAccountId = requestedAccountId;
        int effectiveJeAccountId = requestedAccountId;
        CheckStatus checkStatus = CheckStatus.None;

        if (paymentMethod == PaymentMethod.Safe)
        {
            if (!safeId.HasValue)
                throw new Exception("يرجى اختيار الخزينة.");
            var safe = await context.Safes.AsNoTracking().FirstOrDefaultAsync(s => s.Id == safeId.Value, cancellationToken)
                ?? throw new Exception("الخزينة المحددة غير موجودة.");
            if (!safe.IsActive)
                throw new Exception($"الخزينة '{safe.NameAr}' غير نشطة.");
            if (enforceRls && !await context.UserSafes.AsNoTracking().AnyAsync(us => us.SafeId == safe.Id && us.UserId == currentUser!.UserId, cancellationToken))
                throw new UnauthorizedAccessException("ليس لديك صلاحية استخدام هذه الخزينة.");

            headerAccountId = safe.AccountId;
            effectiveJeAccountId = safe.AccountId;
        }
        else if (paymentMethod == PaymentMethod.Bank)
        {
            if (!bankId.HasValue)
                throw new Exception("يرجى اختيار البنك.");
            var bank = await context.Banks.AsNoTracking().FirstOrDefaultAsync(b => b.Id == bankId.Value, cancellationToken)
                ?? throw new Exception("البنك المحدد غير موجود.");
            if (!bank.IsActive)
                throw new Exception($"البنك '{bank.NameAr}' غير نشط.");
            if (enforceRls && !await context.UserBanks.AsNoTracking().AnyAsync(ub => ub.BankId == bank.Id && ub.UserId == currentUser!.UserId, cancellationToken))
                throw new UnauthorizedAccessException("ليس لديك صلاحية استخدام هذا البنك.");

            headerAccountId = bank.AccountId;
            effectiveJeAccountId = bank.AccountId;
        }
        else if (paymentMethod == PaymentMethod.Check)
        {
            if (!bankId.HasValue)
                throw new Exception("يرجى اختيار البنك المرتبط بالشيك.");
            var bank = await context.Banks.AsNoTracking().FirstOrDefaultAsync(b => b.Id == bankId.Value, cancellationToken)
                ?? throw new Exception("البنك المحدد غير موجود.");
            if (!bank.IsActive)
                throw new Exception($"البنك '{bank.NameAr}' غير نشط.");
            if (enforceRls && !await context.UserBanks.AsNoTracking().AnyAsync(ub => ub.BankId == bank.Id && ub.UserId == currentUser!.UserId, cancellationToken))
                throw new UnauthorizedAccessException("ليس لديك صلاحية استخدام هذا البنك.");

            if (string.IsNullOrWhiteSpace(checkNumber))
                throw new Exception("رقم الشيك مطلوب.");
            if (!checkDate.HasValue)
                throw new Exception("تاريخ استحقاق الشيك مطلوب.");
            if (string.IsNullOrWhiteSpace(checkBankName))
                throw new Exception("اسم البنك المسحوب عليه الشيك مطلوب.");

            headerAccountId = bank.AccountId;

            if (useCheckLifecycle)
            {
                int? intermediaryAccId = voucherType == VoucherType.Receipt
                    ? settings?.ChecksUnderCollectionAccountId
                    : settings?.NotesPayableAccountId;

                if (intermediaryAccId.HasValue && intermediaryAccId.Value > 0)
                {
                    effectiveJeAccountId = intermediaryAccId.Value;
                    checkStatus = CheckStatus.UnderCollection;
                }
                else
                {
                    // Fallback to direct bank posting when intermediary check accounts are not yet configured
                    effectiveJeAccountId = bank.AccountId;
                    checkStatus = CheckStatus.Collected;
                }
            }
            else
            {
                effectiveJeAccountId = bank.AccountId;
                checkStatus = CheckStatus.Collected;
            }
        }
        else if (paymentMethod == PaymentMethod.Account)
        {
            if (requestedAccountId <= 0)
                throw new Exception("يرجى اختيار الحساب الرئيسي.");
            if (enforceRls && !await context.UserAccounts.AsNoTracking().AnyAsync(ua => ua.AccountId == requestedAccountId && ua.UserId == currentUser!.UserId, cancellationToken))
                throw new UnauthorizedAccessException("ليس لديك صلاحية استخدام هذا الحساب.");
            headerAccountId = requestedAccountId;
            effectiveJeAccountId = requestedAccountId;
        }

        // Validate all involved accounts exist, active, non-summary
        var accountIds = lines.Select(l => l.AccountId).ToList();
        accountIds.Add(headerAccountId);
        accountIds.Add(effectiveJeAccountId);
        var distinctAccIds = accountIds.Distinct().ToList();

        var accounts = await context.Accounts
            .AsNoTracking()
            .Where(a => distinctAccIds.Contains(a.Id))
            .ToListAsync(cancellationToken);

        if (accounts.Count != distinctAccIds.Count)
            throw new Exception("يوجد حساب غير موجود في دليل الحسابات.");

        var summaryAccounts = accounts.Where(a => a.IsSummary).ToList();
        if (summaryAccounts.Any())
            throw new Exception($"لا يمكن الترحيل على حساب تجميعي: {string.Join(", ", summaryAccounts.Select(a => a.AccountNameAr))}");

        var inactiveAccounts = accounts.Where(a => !a.IsActive).ToList();
        if (inactiveAccounts.Any())
            throw new Exception($"لا يمكن الترحيل على حساب غير نشط: {string.Join(", ", inactiveAccounts.Select(a => a.AccountNameAr))}");

        // Validate cost centers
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

        // Validate Customers & Vendors
        var customerIds = lines.Where(l => l.CustomerId.HasValue).Select(l => l.CustomerId!.Value).Distinct().ToList();
        if (customerIds.Any())
        {
            var customers = await context.Customers.AsNoTracking().Where(c => customerIds.Contains(c.Id)).ToListAsync(cancellationToken);
            if (customers.Count != customerIds.Count) throw new Exception("يوجد عميل غير موجود.");
            if (customers.Any(c => !c.IsActive)) throw new Exception("لا يمكن الترحيل لعميل غير نشط.");
            if (enforceRls)
            {
                foreach (var cust in customers)
                {
                    if (!await PartySubledgerHelper.CanAccessCustomerAsync(context, cust, currentUser!.UserId, cancellationToken))
                        throw new UnauthorizedAccessException("ليس لديك صلاحية على أحد العملاء المحددين.");
                }
            }
        }

        var vendorIds = lines.Where(l => l.VendorId.HasValue).Select(l => l.VendorId!.Value).Distinct().ToList();
        if (vendorIds.Any())
        {
            var vendors = await context.Vendors.AsNoTracking().Where(v => vendorIds.Contains(v.Id)).ToListAsync(cancellationToken);
            if (vendors.Count != vendorIds.Count) throw new Exception("يوجد مورد غير موجود.");
            if (vendors.Any(v => !v.IsActive)) throw new Exception("لا يمكن الترحيل لمورد غير نشط.");
            if (enforceRls)
            {
                foreach (var vend in vendors)
                {
                    if (!await PartySubledgerHelper.CanAccessVendorAsync(context, vend, currentUser!.UserId, cancellationToken))
                        throw new UnauthorizedAccessException("ليس لديك صلاحية على أحد الموردين المحددين.");
                }
            }
        }

        return (effectiveJeAccountId, checkStatus);
    }

    public static async Task<string> GenerateNextVoucherNumberAsync(
        IERPDbContext context,
        VoucherType voucherType,
        DateTime? voucherDate = null,
        CancellationToken cancellationToken = default)
    {
        var date = (voucherDate ?? DateTime.Today).Date;
        var prefix = voucherType == VoucherType.Receipt ? "RV-" : "PV-";
        var dayPrefix = $"{prefix}{date:yyyyMMdd}-";

        var numbers = await context.Vouchers
            .AsNoTracking()
            .Where(v => v.VoucherType == voucherType && v.VoucherNumber.StartsWith(dayPrefix))
            .Select(v => v.VoucherNumber)
            .ToListAsync(cancellationToken);

        int maxSeq = 0;
        foreach (var num in numbers)
        {
            var suffix = num.Length > dayPrefix.Length ? num.Substring(dayPrefix.Length) : "";
            if (int.TryParse(suffix, out var seq) && seq > maxSeq) maxSeq = seq;
        }
        return $"{dayPrefix}{(maxSeq + 1):D4}";
    }
}
