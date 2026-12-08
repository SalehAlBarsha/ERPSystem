using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using ERPSystem.Domain.Procurement.Enums;
using ERPSystem.Domain.Sales.Enums;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.Services;

public class VoucherAllocationInput
{
    public int? SalesInvoiceId { get; set; }
    public int? PurchaseInvoiceId { get; set; }
    public decimal AllocatedAmount { get; set; }
    public string? Notes { get; set; }
}

public static class VoucherAllocationHelper
{
    public static async Task<List<VoucherAllocation>> ValidateAndBuildAllocationsAsync(
        IERPDbContext context,
        VoucherType voucherType,
        decimal voucherBaseAmount,
        DateTime allocationDate,
        List<VoucherAllocationInput>? inputs,
        List<int> lineCustomerIds,
        List<int> lineVendorIds,
        CancellationToken cancellationToken)
    {
        if (inputs == null || !inputs.Any())
            return new List<VoucherAllocation>();

        decimal sumAllocated = 0m;
        foreach (var item in inputs)
        {
            bool hasSales = item.SalesInvoiceId.HasValue;
            bool hasPurchase = item.PurchaseInvoiceId.HasValue;
            if (hasSales == hasPurchase)
                throw new Exception("كل تخصيص يجب أن يرتبط إما بفاتورة مبيعات أو بفاتورة مشتريات.");
            if (item.AllocatedAmount <= 0)
                throw new Exception("مبلغ التخصيص يجب أن يكون أكبر من صفر.");
            sumAllocated += item.AllocatedAmount;
        }

        if (sumAllocated > voucherBaseAmount + 0.01m)
            throw new Exception($"إجمالي المبالغ المخصصة للفواتير ({sumAllocated:N2}) يتجاوز قيمة السند ({voucherBaseAmount:N2}).");

        var salesIds = inputs.Where(i => i.SalesInvoiceId.HasValue).Select(i => i.SalesInvoiceId!.Value).Distinct().ToList();
        var purchaseIds = inputs.Where(i => i.PurchaseInvoiceId.HasValue).Select(i => i.PurchaseInvoiceId!.Value).Distinct().ToList();

        if (salesIds.Any())
        {
            if (voucherType != VoucherType.Receipt)
                throw new Exception("تخصيص فواتير المبيعات متاح في سندات القبض فقط.");

            var salesInvoices = await context.SalesInvoices
                .AsNoTracking()
                .Where(s => salesIds.Contains(s.Id))
                .ToDictionaryAsync(s => s.Id, cancellationToken);

            foreach (var grp in inputs.Where(i => i.SalesInvoiceId.HasValue).GroupBy(i => i.SalesInvoiceId!.Value))
            {
                if (!salesInvoices.TryGetValue(grp.Key, out var inv))
                    throw new Exception($"فاتورة المبيعات رقم {grp.Key} غير موجودة.");
                if (inv.Status == SalesInvoiceStatus.Draft || inv.Status == SalesInvoiceStatus.Cancelled)
                    throw new Exception($"لا يمكن تخصيص سند على فاتورة مسودة أو ملغاة ({inv.InvoiceNumber}).");
                if (inv.InvoiceType == SalesInvoiceType.Return)
                    throw new Exception($"لا يمكن تخصيص سند على مرتجع مبيعات ({inv.InvoiceNumber}).");
                if (lineCustomerIds.Any() && !lineCustomerIds.Contains(inv.CustomerId))
                    throw new Exception($"الفاتورة {inv.InvoiceNumber} لا تخص العميل المحدد في أسطر السند.");
                decimal grpSum = grp.Sum(x => x.AllocatedAmount);
                if (grpSum > inv.RemainingAmount + 0.01m)
                    throw new Exception($"المبلغ المخصص ({grpSum:N2}) يتجاوز المتبقي على الفاتورة {inv.InvoiceNumber} ({inv.RemainingAmount:N2}).");
            }
        }

        if (purchaseIds.Any())
        {
            if (voucherType != VoucherType.Payment)
                throw new Exception("تخصيص فواتير المشتريات متاح في سندات الصرف فقط.");

            var purchaseInvoices = await context.PurchaseInvoices
                .AsNoTracking()
                .Where(p => purchaseIds.Contains(p.Id))
                .ToDictionaryAsync(p => p.Id, cancellationToken);

            foreach (var grp in inputs.Where(i => i.PurchaseInvoiceId.HasValue).GroupBy(i => i.PurchaseInvoiceId!.Value))
            {
                if (!purchaseInvoices.TryGetValue(grp.Key, out var inv))
                    throw new Exception($"فاتورة المشتريات رقم {grp.Key} غير موجودة.");
                if (inv.Status != PurchaseInvoiceStatus.Posted)
                    throw new Exception($"لا يمكن تخصيص سند على فاتورة مشتريات غير مرحلة ({inv.InvoiceNumber}).");
                if (inv.InvoiceType == PurchaseInvoiceType.Return)
                    throw new Exception($"لا يمكن تخصيص سند على مرتجع مشتريات ({inv.InvoiceNumber}).");
                if (lineVendorIds.Any() && !lineVendorIds.Contains(inv.VendorId))
                    throw new Exception($"الفاتورة {inv.InvoiceNumber} لا تخص المورد المحدد في أسطر السند.");
                decimal grpSum = grp.Sum(x => x.AllocatedAmount);
                if (grpSum > inv.RemainingAmount + 0.01m)
                    throw new Exception($"المبلغ المخصص ({grpSum:N2}) يتجاوز المتبقي على فاتورة المشتريات {inv.InvoiceNumber} ({inv.RemainingAmount:N2}).");
            }
        }

        return inputs.Select(i => new VoucherAllocation
        {
            SalesInvoiceId = i.SalesInvoiceId,
            PurchaseInvoiceId = i.PurchaseInvoiceId,
            AllocatedAmount = i.AllocatedAmount,
            AllocationDate = allocationDate,
            Notes = i.Notes?.Trim(),
            CreatedAt = DateTime.UtcNow
        }).ToList();
    }

    public static async Task ApplyVoucherAllocationsAsync(
        IERPDbContext context,
        int voucherId,
        bool isReversal,
        CancellationToken cancellationToken)
    {
        var allocations = await context.VoucherAllocations
            .Include(a => a.SalesInvoice)
            .Include(a => a.PurchaseInvoice)
            .Where(a => a.VoucherId == voucherId)
            .ToListAsync(cancellationToken);

        foreach (var alloc in allocations)
        {
            ApplySingleAllocation(alloc, isReversal);
        }
    }

    public static async Task ApplyAllocationsListAsync(
        IERPDbContext context,
        IEnumerable<VoucherAllocation> allocations,
        bool isReversal,
        CancellationToken cancellationToken)
    {
        var list = allocations.ToList();
        if (!list.Any()) return;

        var salesIds = list.Where(a => a.SalesInvoiceId.HasValue).Select(a => a.SalesInvoiceId!.Value).Distinct().ToList();
        var purchaseIds = list.Where(a => a.PurchaseInvoiceId.HasValue).Select(a => a.PurchaseInvoiceId!.Value).Distinct().ToList();

        var salesMap = salesIds.Any()
            ? await context.SalesInvoices.Where(s => salesIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, cancellationToken)
            : new Dictionary<int, Domain.Sales.Entities.SalesInvoice>();

        var purchaseMap = purchaseIds.Any()
            ? await context.PurchaseInvoices.Where(p => purchaseIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, cancellationToken)
            : new Dictionary<int, Domain.Procurement.Entities.PurchaseInvoice>();

        foreach (var alloc in list)
        {
            if (alloc.SalesInvoiceId.HasValue && alloc.SalesInvoice == null && salesMap.TryGetValue(alloc.SalesInvoiceId.Value, out var s))
                alloc.SalesInvoice = s;
            if (alloc.PurchaseInvoiceId.HasValue && alloc.PurchaseInvoice == null && purchaseMap.TryGetValue(alloc.PurchaseInvoiceId.Value, out var p))
                alloc.PurchaseInvoice = p;

            ApplySingleAllocation(alloc, isReversal);
        }
    }

    private static void ApplySingleAllocation(VoucherAllocation alloc, bool isReversal)
    {
        if (alloc.SalesInvoice != null)
        {
            var inv = alloc.SalesInvoice;
            if (!isReversal)
            {
                if (alloc.AllocatedAmount > inv.RemainingAmount + 0.01m)
                    throw new Exception($"المبلغ المخصص ({alloc.AllocatedAmount:N2}) يتجاوز الرصيد المتبقي لفاتورة المبيعات {inv.InvoiceNumber} ({inv.RemainingAmount:N2}).");
                inv.PaidAmount += alloc.AllocatedAmount;
                inv.RemainingAmount = Math.Max(0, inv.RemainingAmount - alloc.AllocatedAmount);
            }
            else
            {
                inv.PaidAmount = Math.Max(0, inv.PaidAmount - alloc.AllocatedAmount);
                inv.RemainingAmount += alloc.AllocatedAmount;
            }
            inv.UpdatedAt = DateTime.UtcNow;
        }

        if (alloc.PurchaseInvoice != null)
        {
            var pinv = alloc.PurchaseInvoice;
            if (!isReversal)
            {
                if (alloc.AllocatedAmount > pinv.RemainingAmount + 0.01m)
                    throw new Exception($"المبلغ المخصص ({alloc.AllocatedAmount:N2}) يتجاوز الرصيد المتبقي لفاتورة المشتريات {pinv.InvoiceNumber} ({pinv.RemainingAmount:N2}).");
                pinv.PaidAmount += alloc.AllocatedAmount;
                pinv.RemainingAmount = Math.Max(0, pinv.RemainingAmount - alloc.AllocatedAmount);
            }
            else
            {
                pinv.PaidAmount = Math.Max(0, pinv.PaidAmount - alloc.AllocatedAmount);
                pinv.RemainingAmount += alloc.AllocatedAmount;
            }
            pinv.UpdatedAt = DateTime.UtcNow;
        }
    }

    public static async Task ApplyByJournalEntryIdAsync(
        IERPDbContext context,
        int journalEntryId,
        bool isReversal,
        CancellationToken cancellationToken)
    {
        var voucherId = await context.Vouchers
            .AsNoTracking()
            .Where(v => v.JournalEntryId == journalEntryId)
            .Select(v => (int?)v.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (voucherId.HasValue)
        {
            await ApplyVoucherAllocationsAsync(context, voucherId.Value, isReversal, cancellationToken);
        }
    }
}
