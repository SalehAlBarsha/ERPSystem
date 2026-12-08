using ERPSystem.Application.Accounting.Services;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using ERPSystem.Domain.Inventory.Entities;
using ERPSystem.Domain.Inventory.Enums;
using ERPSystem.Domain.Procurement.Entities;
using ERPSystem.Domain.Procurement.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Procurement.PurchaseInvoices;

public class PurchaseInvoiceLineInput
{
    public int? ItemId { get; set; }
    public string? Description { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TaxPercentage { get; set; } = 15m;
}

public class CreatePurchaseInvoiceCommand : IRequest<int>
{
    public PurchaseInvoiceType InvoiceType { get; set; } = PurchaseInvoiceType.Credit;
    public DateTime InvoiceDate { get; set; } = DateTime.Today;
    public DateTime? DueDate { get; set; }
    public string? VendorInvoiceNumber { get; set; }
    public int VendorId { get; set; }
    public int BranchId { get; set; }
    public int WarehouseId { get; set; }
    public int? PurchaseOrderId { get; set; }
    public int? GoodsReceiptId { get; set; }
    public int? CostCenterId { get; set; }
    public int? CurrencyId { get; set; }
    public decimal ExchangeRate { get; set; } = 1m;
    public decimal DiscountAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public int? SafeId { get; set; }
    public int? BankId { get; set; }
    public int? OriginalInvoiceId { get; set; }
    public string? Notes { get; set; }
    public bool PostImmediately { get; set; }
    public List<PurchaseInvoiceLineInput> Lines { get; set; } = new();
}

public class UpdatePurchaseInvoiceCommand : IRequest<bool>
{
    public int Id { get; set; }
    public PurchaseInvoiceType InvoiceType { get; set; } = PurchaseInvoiceType.Credit;
    public DateTime InvoiceDate { get; set; } = DateTime.Today;
    public DateTime? DueDate { get; set; }
    public string? VendorInvoiceNumber { get; set; }
    public int VendorId { get; set; }
    public int BranchId { get; set; }
    public int WarehouseId { get; set; }
    public int? PurchaseOrderId { get; set; }
    public int? GoodsReceiptId { get; set; }
    public int? CostCenterId { get; set; }
    public int? CurrencyId { get; set; }
    public decimal ExchangeRate { get; set; } = 1m;
    public decimal DiscountAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public int? SafeId { get; set; }
    public int? BankId { get; set; }
    public int? OriginalInvoiceId { get; set; }
    public string? Notes { get; set; }
    public List<PurchaseInvoiceLineInput> Lines { get; set; } = new();
}

public class PostPurchaseInvoiceCommand : IRequest<bool>
{
    public int Id { get; set; }
    public int? SafeId { get; set; }
    public int? BankId { get; set; }
}

public class CancelPurchaseInvoiceCommand : IRequest<bool>
{
    public int Id { get; set; }
    public string? Reason { get; set; }
}

public class DeletePurchaseInvoiceCommand : IRequest<bool>
{
    public int Id { get; set; }
}

internal static class PurchaseInvoiceProcessor
{
    public static async Task<(int CurrencyId, decimal ExchangeRate)> ResolveCurrencyAsync(
        IERPDbContext context, int? requestedCurrencyId, decimal requestedRate, CancellationToken ct)
    {
        var baseCurr = await context.Currencies.AsNoTracking().FirstOrDefaultAsync(c => c.IsBaseCurrency, ct)
            ?? throw new Exception("لا توجد عملة أساسية معرفة في النظام.");

        if (!requestedCurrencyId.HasValue || requestedCurrencyId.Value == baseCurr.Id)
            return (baseCurr.Id, 1m);

        var curr = await context.Currencies.AsNoTracking().FirstOrDefaultAsync(c => c.Id == requestedCurrencyId.Value && c.IsActive, ct)
            ?? throw new Exception("العملة المحددة غير موجودة أو غير نشطة.");

        decimal rate = requestedRate > 0 ? requestedRate : curr.ExchangeRate;
        if (rate <= 0) throw new Exception("سعر الصرف يجب أن يكون أكبر من صفر.");
        return (curr.Id, rate);
    }

    public static void BuildLinesAndTotals(
        PurchaseInvoice invoice,
        List<PurchaseInvoiceLineInput> lineInputs,
        decimal headerDiscount,
        decimal paidAmount)
    {
        if (lineInputs == null || !lineInputs.Any())
            throw new Exception("يجب إضافة بند واحد على الأقل في الفاتورة.");

        decimal subTotal = 0m;
        decimal totalTax = 0m;
        var builtLines = new List<PurchaseInvoiceLine>();
        int order = 1;

        foreach (var l in lineInputs)
        {
            if (l.Quantity <= 0) throw new Exception("الكمية يجب أن تكون أكبر من الصفر.");
            if (l.UnitPrice < 0) throw new Exception("سعر الوحدة لا يمكن أن يكون سالباً.");
            if (!l.ItemId.HasValue && string.IsNullOrWhiteSpace(l.Description))
                throw new Exception("يجب تحديد الصنف أو إدخال وصف للبند.");

            decimal gross = Math.Round(l.Quantity * l.UnitPrice, 4, MidpointRounding.AwayFromZero);
            decimal lineNet = Math.Max(0, gross - l.DiscountAmount);
            decimal lineTax = Math.Round(lineNet * (l.TaxPercentage / 100m), 4, MidpointRounding.AwayFromZero);
            decimal lineTotal = lineNet + lineTax;

            subTotal += lineNet;
            totalTax += lineTax;

            builtLines.Add(new PurchaseInvoiceLine
            {
                ItemId = l.ItemId,
                Description = l.Description?.Trim(),
                Quantity = l.Quantity,
                UnitPrice = l.UnitPrice,
                DiscountAmount = l.DiscountAmount,
                TaxPercentage = l.TaxPercentage,
                TaxAmount = lineTax,
                LineTotal = lineTotal,
                LineOrder = order++
            });
        }

        if (headerDiscount < 0 || headerDiscount > subTotal)
            throw new Exception("الخصم الإجمالي غير صالح.");

        decimal grandTotal = Math.Round(subTotal - headerDiscount + totalTax, 4, MidpointRounding.AwayFromZero);
        if (paidAmount < 0 || paidAmount > grandTotal + 0.01m)
            throw new Exception("المبلغ المدفوع لا يمكن أن يكون سالباً أو أكبر من إجمالي الفاتورة.");

        invoice.SubTotal = subTotal;
        invoice.DiscountAmount = headerDiscount;
        invoice.TaxAmount = totalTax;
        invoice.TotalAmount = grandTotal;
        invoice.PaidAmount = paidAmount;
        invoice.RemainingAmount = Math.Max(0m, grandTotal - paidAmount);
        invoice.Lines = builtLines;
    }

    public static async Task PostInvoiceAsync(
        IERPDbContext context,
        PurchaseInvoice invoice,
        int? safeId,
        int? bankId,
        string? username,
        CancellationToken ct)
    {
        if (invoice.Status != PurchaseInvoiceStatus.Draft)
            throw new Exception("لا يمكن ترحيل هذه الفاتورة لأنها ليست في حالة مسودة.");

        var useTx = context.Database.ProviderName != "Microsoft.EntityFrameworkCore.InMemory" && context.Database.CurrentTransaction == null;
        await using var tx = useTx ? await context.Database.BeginTransactionAsync(ct) : null;

        var period = await AccountingTreeHelper.GetOpenFiscalPeriodAsync(context, invoice.InvoiceDate, ct);
        var vendor = await context.Vendors.FirstOrDefaultAsync(v => v.Id == invoice.VendorId, ct)
            ?? throw new Exception("المورد غير موجود.");
        var branch = await context.Branches.AsNoTracking().FirstOrDefaultAsync(b => b.Id == invoice.BranchId, ct)
            ?? throw new Exception("الفرع غير موجود.");
        var warehouse = await context.Warehouses.AsNoTracking().FirstOrDefaultAsync(w => w.Id == invoice.WarehouseId, ct)
            ?? throw new Exception("المستودع غير موجود.");

        var sysSettings = await context.SystemSettings.AsNoTracking().ToDictionaryAsync(s => s.Key, s => s.Value, ct);
        int TryGetSettingInt(params string[] keys)
        {
            foreach (var k in keys)
            {
                if (sysSettings.TryGetValue(k, out var val) && int.TryParse(val, out var id) && id > 0)
                    return id;
            }
            return 0;
        }

        decimal rate = invoice.ExchangeRate > 0 ? invoice.ExchangeRate : 1m;
        int currencyId = invoice.CurrencyId
            ?? (await context.Currencies.AsNoTracking().FirstOrDefaultAsync(c => c.IsBaseCurrency, ct))?.Id
            ?? throw new Exception("لا توجد عملة أساسية في النظام.");

        bool isReturn = invoice.InvoiceType == PurchaseInvoiceType.Return;
        var itemLines = invoice.Lines.Where(l => l.ItemId.HasValue).ToList();
        var expenseLines = invoice.Lines.Where(l => !l.ItemId.HasValue).ToList();

        // Check if GoodsReceipt already posted inventory
        bool goodsReceiptAlreadyPosted = false;
        if (invoice.GoodsReceiptId.HasValue && !isReturn)
        {
            var gr = await context.GoodsReceipts.AsNoTracking().FirstOrDefaultAsync(g => g.Id == invoice.GoodsReceiptId.Value, ct);
            if (gr != null)
            {
                goodsReceiptAlreadyPosted = await context.InventoryMovements
                    .AsNoTracking()
                    .AnyAsync(m => m.Reference == gr.ReceiptNumber && m.Status == MovementStatus.Posted, ct);
            }
        }

        // Inventory update & Movement creation (when invoice handles stock)
        InventoryMovement? movement = null;
        if (itemLines.Any() && !goodsReceiptAlreadyPosted)
        {
            var movPrefix = isReturn ? "PRINV-" : "PINV-";
            var todayStr = invoice.InvoiceDate.ToString("yyyyMMdd");
            int movCount = await context.InventoryMovements.CountAsync(m => m.MovementNumber.StartsWith($"{movPrefix}{todayStr}"), ct);
            var movLines = new List<InventoryMovementLine>();
            int mOrder = 1;

            foreach (var line in itemLines)
            {
                var item = await context.Items.FindAsync(new object[] { line.ItemId!.Value }, ct)
                    ?? throw new Exception($"الصنف رقم {line.ItemId} غير موجود.");

                decimal lineNetBase = Math.Round((line.Quantity * line.UnitPrice - line.DiscountAmount) * rate, 4, MidpointRounding.AwayFromZero);
                decimal unitCostBase = line.Quantity > 0 ? Math.Round(lineNetBase / line.Quantity, 4, MidpointRounding.AwayFromZero) : 0m;

                var bal = await context.ItemWarehouseBalances
                    .FirstOrDefaultAsync(b => b.ItemId == item.Id && b.WarehouseId == invoice.WarehouseId, ct);

                if (isReturn)
                {
                    if (bal == null || bal.Quantity < line.Quantity)
                        throw new Exception($"الرصيد المتاح في المستودع غير كافٍ لإرجاع الصنف '{item.NameAr}'.");
                    bal.Quantity -= line.Quantity;
                    bal.TotalValue = bal.Quantity * bal.AverageCost;
                }
                else
                {
                    if (bal == null)
                    {
                        bal = new ItemWarehouseBalance
                        {
                            ItemId = item.Id,
                            WarehouseId = invoice.WarehouseId,
                            Quantity = line.Quantity,
                            AverageCost = unitCostBase,
                            TotalValue = lineNetBase
                        };
                        context.ItemWarehouseBalances.Add(bal);
                    }
                    else
                    {
                        decimal existingVal = bal.Quantity * bal.AverageCost;
                        decimal newQty = bal.Quantity + line.Quantity;
                        bal.AverageCost = newQty > 0 ? Math.Round((existingVal + lineNetBase) / newQty, 4, MidpointRounding.AwayFromZero) : unitCostBase;
                        bal.Quantity = newQty;
                        bal.TotalValue = Math.Round(newQty * bal.AverageCost, 4, MidpointRounding.AwayFromZero);
                    }

                    item.CurrentCost = bal.AverageCost;
                    item.LastPurchaseCost = unitCostBase;
                }

                movLines.Add(new InventoryMovementLine
                {
                    ItemId = item.Id,
                    Quantity = line.Quantity,
                    UnitCost = unitCostBase,
                    TotalCost = lineNetBase,
                    LineOrder = mOrder++
                });
            }

            movement = new InventoryMovement
            {
                MovementNumber = $"{movPrefix}{todayStr}-{(movCount + 1):D4}",
                MovementType = isReturn ? MovementType.PurchaseReturn : MovementType.GoodsReceipt,
                Status = MovementStatus.Posted,
                MovementDate = invoice.InvoiceDate,
                Description = $"{(isReturn ? "مرتجع مشتريات" : "فاتورة مشتريات")} {invoice.InvoiceNumber}",
                Reference = invoice.InvoiceNumber,
                WarehouseId = invoice.WarehouseId,
                VendorId = invoice.VendorId,
                CostCenterId = invoice.CostCenterId,
                CreatedAt = DateTime.UtcNow,
                ApprovedAt = DateTime.UtcNow,
                ApprovedBy = username ?? "System",
                Lines = movLines
            };
            context.InventoryMovements.Add(movement);
            await context.SaveChangesAsync(ct);
            invoice.InventoryMovementId = movement.Id;
        }

        // Resolve GL accounts
        int inventoryAccountId = warehouse.InventoryAccountId ?? TryGetSettingInt("InventoryAccountId");
        if (itemLines.Any() && inventoryAccountId <= 0)
            throw new Exception("حساب المخزون الافتراضي غير محدد في إعدادات المخزون أو المستودع.");

        int expenseAccountId = TryGetSettingInt("PurchaseExpenseAccountId", "COGSAccountId", "InventoryAccountId");
        if (expenseAccountId <= 0) expenseAccountId = inventoryAccountId;
        if (expenseLines.Any() && expenseAccountId <= 0)
            throw new Exception("حساب مصاريف المشتريات الافتراضي غير محدد.");

        int vendorAccountId = vendor.AccountId ?? TryGetSettingInt("VendorPayableAccountId");
        if (vendorAccountId <= 0)
            throw new Exception("حساب المورد أو حساب ذمم الموردين الافتراضي غير محدد.");

        int taxAccountId = TryGetSettingInt("PurchaseTaxAccountId", "POSTaxAccountId", "TaxAccountId");
        if (taxAccountId <= 0) taxAccountId = branch.TaxAccountId ?? 0;
        if (invoice.TaxAmount > 0 && taxAccountId <= 0)
            throw new Exception("حساب ضريبة المدخلات غير محدد في إعدادات النظام أو الفرع.");

        decimal itemNetFc = itemLines.Sum(l => Math.Max(0, l.Quantity * l.UnitPrice - l.DiscountAmount));
        decimal expenseNetFc = expenseLines.Sum(l => Math.Max(0, l.Quantity * l.UnitPrice - l.DiscountAmount));

        // Allocate header discount proportionally between inventory and expense lines
        if (invoice.DiscountAmount > 0 && invoice.SubTotal > 0)
        {
            decimal ratio = (invoice.SubTotal - invoice.DiscountAmount) / invoice.SubTotal;
            itemNetFc = Math.Round(itemNetFc * ratio, 4, MidpointRounding.AwayFromZero);
            expenseNetFc = (invoice.SubTotal - invoice.DiscountAmount) - itemNetFc;
        }

        decimal baseItems = Math.Round(itemNetFc * rate, 4, MidpointRounding.AwayFromZero);
        decimal baseExpenses = Math.Round(expenseNetFc * rate, 4, MidpointRounding.AwayFromZero);
        decimal baseTax = Math.Round(invoice.TaxAmount * rate, 4, MidpointRounding.AwayFromZero);
        decimal baseTotal = baseItems + baseExpenses + baseTax;

        var jeNumber = await AccountingTreeHelper.GetNextJournalEntryNumberAsync(context, ct);
        var je = new JournalEntry
        {
            EntryNumber = jeNumber,
            EntryDate = invoice.InvoiceDate,
            Description = $"{(isReturn ? "مرتجع مشتريات" : "فاتورة مشتريات")} رقم {invoice.InvoiceNumber} - المورد {vendor.NameAr}",
            Reference = invoice.InvoiceNumber,
            Status = JournalEntryStatus.Posted,
            PostedAt = DateTime.UtcNow,
            PostedBy = username ?? "System",
            CreatedAt = DateTime.UtcNow,
            CurrencyId = currencyId,
            ExchangeRate = rate,
            FiscalPeriodId = period.Id,
            Lines = new List<JournalEntryLine>()
        };

        int jeOrder = 1;
        void AddBalancedLine(int accountId, decimal drFc, decimal crFc, decimal drBase, decimal crBase, string desc, int? vId = null)
        {
            je.Lines.Add(new JournalEntryLine
            {
                AccountId = accountId,
                VendorId = vId,
                CostCenterId = invoice.CostCenterId,
                DebitAmount = isReturn ? crFc : drFc,
                CreditAmount = isReturn ? drFc : crFc,
                BaseDebitAmount = isReturn ? crBase : drBase,
                BaseCreditAmount = isReturn ? drBase : crBase,
                Description = desc,
                LineOrder = jeOrder++
            });
        }

        if (itemNetFc > 0)
        {
            int targetInvAcc = goodsReceiptAlreadyPosted
                ? (TryGetSettingInt("GoodsInTransitAccountId") is > 0 and var git ? git : inventoryAccountId)
                : inventoryAccountId;
            AddBalancedLine(targetInvAcc, itemNetFc, 0m, baseItems, 0m, $"قيمة أصناف فاتورة المشتريات {invoice.InvoiceNumber}");
        }

        if (expenseNetFc > 0)
            AddBalancedLine(expenseAccountId, expenseNetFc, 0m, baseExpenses, 0m, $"مشتريات خدمات/مصروفات {invoice.InvoiceNumber}");

        if (invoice.TaxAmount > 0)
            AddBalancedLine(taxAccountId, invoice.TaxAmount, 0m, baseTax, 0m, $"ضريبة القيمة المضافة مدخلات {invoice.InvoiceNumber}");

        AddBalancedLine(vendorAccountId, 0m, invoice.TotalAmount, 0m, baseTotal, $"استحقاق المورد {vendor.NameAr} ({invoice.InvoiceNumber})", vendor.Id);

        if (invoice.PaidAmount > 0 && !isReturn)
        {
            int? payAccId = null;
            if (safeId.HasValue)
            {
                var safe = await context.Safes.AsNoTracking().FirstOrDefaultAsync(s => s.Id == safeId.Value && s.IsActive, ct)
                    ?? throw new Exception("الخزينة المحددة غير موجودة أو غير نشطة.");
                payAccId = safe.AccountId;
            }
            else if (bankId.HasValue)
            {
                var bank = await context.Banks.AsNoTracking().FirstOrDefaultAsync(b => b.Id == bankId.Value && b.IsActive, ct)
                    ?? throw new Exception("البنك المحدد غير موجود أو غير نشط.");
                payAccId = bank.AccountId;
            }
            else
            {
                int fallbackSafeId = TryGetSettingInt("MainSafeAccountId");
                if (fallbackSafeId > 0) payAccId = fallbackSafeId;
            }

            if (!payAccId.HasValue || payAccId.Value <= 0)
                throw new Exception("يرجى تحديد الخزينة أو البنك لسداد الدفعة المقدمة للفاتورة.");

            decimal basePaid = Math.Round(invoice.PaidAmount * rate, 4, MidpointRounding.AwayFromZero);
            AddBalancedLine(vendorAccountId, invoice.PaidAmount, 0m, basePaid, 0m, $"سداد مع الفاتورة {invoice.InvoiceNumber}", vendor.Id);
            AddBalancedLine(payAccId.Value, 0m, invoice.PaidAmount, 0m, basePaid, $"دفع للمورد {vendor.NameAr} ({invoice.InvoiceNumber})");
        }

        context.JournalEntries.Add(je);
        await context.SaveChangesAsync(ct);

        invoice.Status = PurchaseInvoiceStatus.Posted;
        invoice.JournalEntryId = je.Id;
        invoice.UpdatedAt = DateTime.UtcNow;

        await PartyBalanceService.ApplyJournalEntryToPartiesAsync(context, je, isReversal: false, "PurchaseInvoice", ct);
        await context.SaveChangesAsync(ct);
        if (tx != null) await tx.CommitAsync(ct);
    }
}

public class CreatePurchaseInvoiceCommandHandler : IRequestHandler<CreatePurchaseInvoiceCommand, int>
{
    private readonly IERPDbContext _context;
    private readonly ICurrentUserService? _currentUserService;

    public CreatePurchaseInvoiceCommandHandler(IERPDbContext context, ICurrentUserService? currentUserService = null)
    {
        _context = context;
        _currentUserService = currentUserService;
    }

    public async Task<int> Handle(CreatePurchaseInvoiceCommand request, CancellationToken cancellationToken)
    {
        var vendor = await _context.Vendors.AsNoTracking().FirstOrDefaultAsync(v => v.Id == request.VendorId, cancellationToken)
            ?? throw new Exception("المورد غير موجود.");

        var (currId, rate) = await PurchaseInvoiceProcessor.ResolveCurrencyAsync(_context, request.CurrencyId, request.ExchangeRate, cancellationToken);

        string prefix = request.InvoiceType == PurchaseInvoiceType.Return ? "PRET-" : "PINV-";
        string dayPrefix = $"{prefix}{request.InvoiceDate:yyyyMMdd}-";
        var lastNum = await _context.PurchaseInvoices
            .AsNoTracking()
            .Where(i => i.InvoiceNumber.StartsWith(dayPrefix))
            .OrderByDescending(i => i.InvoiceNumber)
            .Select(i => i.InvoiceNumber)
            .FirstOrDefaultAsync(cancellationToken);

        int nextSeq = 1;
        if (!string.IsNullOrEmpty(lastNum))
        {
            var parts = lastNum.Split('-');
            if (int.TryParse(parts[^1], out var parsed)) nextSeq = parsed + 1;
        }

        var invoice = new PurchaseInvoice
        {
            InvoiceNumber = $"{dayPrefix}{nextSeq:D4}",
            VendorInvoiceNumber = request.VendorInvoiceNumber?.Trim(),
            InvoiceType = request.InvoiceType,
            Status = PurchaseInvoiceStatus.Draft,
            InvoiceDate = request.InvoiceDate.Date,
            DueDate = request.DueDate?.Date,
            VendorId = vendor.Id,
            BranchId = request.BranchId,
            WarehouseId = request.WarehouseId,
            PurchaseOrderId = request.PurchaseOrderId,
            GoodsReceiptId = request.GoodsReceiptId,
            CostCenterId = request.CostCenterId,
            CurrencyId = currId,
            ExchangeRate = rate,
            OriginalInvoiceId = request.OriginalInvoiceId,
            Notes = request.Notes?.Trim(),
            CreatedAt = DateTime.UtcNow
        };

        PurchaseInvoiceProcessor.BuildLinesAndTotals(invoice, request.Lines, request.DiscountAmount, request.PaidAmount);

        _context.PurchaseInvoices.Add(invoice);
        await _context.SaveChangesAsync(cancellationToken);

        if (request.PostImmediately)
        {
            await PurchaseInvoiceProcessor.PostInvoiceAsync(
                _context, invoice, request.SafeId, request.BankId, _currentUserService?.Username, cancellationToken);
        }

        return invoice.Id;
    }
}

public class UpdatePurchaseInvoiceCommandHandler : IRequestHandler<UpdatePurchaseInvoiceCommand, bool>
{
    private readonly IERPDbContext _context;

    public UpdatePurchaseInvoiceCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(UpdatePurchaseInvoiceCommand request, CancellationToken cancellationToken)
    {
        var invoice = await _context.PurchaseInvoices
            .Include(i => i.Lines)
            .FirstOrDefaultAsync(i => i.Id == request.Id, cancellationToken)
            ?? throw new Exception("فاتورة المشتريات غير موجودة.");

        if (invoice.Status != PurchaseInvoiceStatus.Draft)
            throw new Exception("لا يمكن تعديل فاتورة مشتريات مرحلة أو ملغاة.");

        var (currId, rate) = await PurchaseInvoiceProcessor.ResolveCurrencyAsync(_context, request.CurrencyId, request.ExchangeRate, cancellationToken);

        invoice.InvoiceType = request.InvoiceType;
        invoice.InvoiceDate = request.InvoiceDate.Date;
        invoice.DueDate = request.DueDate?.Date;
        invoice.VendorInvoiceNumber = request.VendorInvoiceNumber?.Trim();
        invoice.VendorId = request.VendorId;
        invoice.BranchId = request.BranchId;
        invoice.WarehouseId = request.WarehouseId;
        invoice.PurchaseOrderId = request.PurchaseOrderId;
        invoice.GoodsReceiptId = request.GoodsReceiptId;
        invoice.CostCenterId = request.CostCenterId;
        invoice.CurrencyId = currId;
        invoice.ExchangeRate = rate;
        invoice.OriginalInvoiceId = request.OriginalInvoiceId;
        invoice.Notes = request.Notes?.Trim();
        invoice.UpdatedAt = DateTime.UtcNow;

        _context.PurchaseInvoiceLines.RemoveRange(invoice.Lines);
        PurchaseInvoiceProcessor.BuildLinesAndTotals(invoice, request.Lines, request.DiscountAmount, request.PaidAmount);

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}

public class PostPurchaseInvoiceCommandHandler : IRequestHandler<PostPurchaseInvoiceCommand, bool>
{
    private readonly IERPDbContext _context;
    private readonly ICurrentUserService? _currentUserService;

    public PostPurchaseInvoiceCommandHandler(IERPDbContext context, ICurrentUserService? currentUserService = null)
    {
        _context = context;
        _currentUserService = currentUserService;
    }

    public async Task<bool> Handle(PostPurchaseInvoiceCommand request, CancellationToken cancellationToken)
    {
        var invoice = await _context.PurchaseInvoices
            .Include(i => i.Lines)
            .FirstOrDefaultAsync(i => i.Id == request.Id, cancellationToken)
            ?? throw new Exception("فاتورة المشتريات غير موجودة.");

        await PurchaseInvoiceProcessor.PostInvoiceAsync(
            _context, invoice, request.SafeId, request.BankId, _currentUserService?.Username, cancellationToken);
        return true;
    }
}

public class CancelPurchaseInvoiceCommandHandler : IRequestHandler<CancelPurchaseInvoiceCommand, bool>
{
    private readonly IERPDbContext _context;
    private readonly ICurrentUserService? _currentUserService;

    public CancelPurchaseInvoiceCommandHandler(IERPDbContext context, ICurrentUserService? currentUserService = null)
    {
        _context = context;
        _currentUserService = currentUserService;
    }

    public async Task<bool> Handle(CancelPurchaseInvoiceCommand request, CancellationToken cancellationToken)
    {
        var invoice = await _context.PurchaseInvoices
            .Include(i => i.Lines)
            .Include(i => i.JournalEntry).ThenInclude(j => j!.Lines)
            .FirstOrDefaultAsync(i => i.Id == request.Id, cancellationToken)
            ?? throw new Exception("فاتورة المشتريات غير موجودة.");

        if (invoice.Status != PurchaseInvoiceStatus.Posted)
            throw new Exception("لا يمكن إلغاء سوى فواتير المشتريات المرحلة.");

        bool hasAllocations = await _context.VoucherAllocations
            .AsNoTracking()
            .AnyAsync(a => a.PurchaseInvoiceId == invoice.Id, cancellationToken);
        if (hasAllocations)
            throw new Exception("لا يمكن إلغاء الفاتورة لأنها مخصصة بسندات صرف. يرجى فك التخصيص من السندات أولاً.");

        var openPeriod = await AccountingTreeHelper.GetOpenFiscalPeriodAsync(_context, DateTime.Today, cancellationToken);

        // Reverse stock movement if one was created by this invoice
        if (invoice.InventoryMovementId.HasValue)
        {
            var mov = await _context.InventoryMovements
                .Include(m => m.Lines)
                .FirstOrDefaultAsync(m => m.Id == invoice.InventoryMovementId.Value, cancellationToken);
            if (mov != null && mov.Status == MovementStatus.Posted)
            {
                bool wasReturn = invoice.InvoiceType == PurchaseInvoiceType.Return;
                foreach (var ml in mov.Lines)
                {
                    var bal = await _context.ItemWarehouseBalances
                        .FirstOrDefaultAsync(b => b.ItemId == ml.ItemId && b.WarehouseId == mov.WarehouseId, cancellationToken);
                    if (bal != null)
                    {
                        if (!wasReturn)
                        {
                            if (bal.Quantity < ml.Quantity)
                                throw new Exception("لا يمكن إلغاء الفاتورة لأن كمية المخزون المصروفة بعد الشراء لا تكفي للعكس.");
                            bal.Quantity -= ml.Quantity;
                        }
                        else
                        {
                            bal.Quantity += ml.Quantity;
                        }
                        bal.TotalValue = bal.Quantity * bal.AverageCost;
                    }
                }
                mov.Status = MovementStatus.Cancelled;
            }
        }

        // Create Reversal JE
        if (invoice.JournalEntry != null && invoice.JournalEntry.Status == JournalEntryStatus.Posted)
        {
            var revNumber = await AccountingTreeHelper.GetNextJournalEntryNumberAsync(_context, cancellationToken);
            var revJe = new JournalEntry
            {
                EntryNumber = revNumber,
                EntryDate = DateTime.Today,
                Description = $"إلغاء فاتورة مشتريات رقم {invoice.InvoiceNumber}" + (string.IsNullOrWhiteSpace(request.Reason) ? "" : $" - {request.Reason}"),
                Reference = $"CAN-{invoice.InvoiceNumber}",
                Status = JournalEntryStatus.Posted,
                FiscalPeriodId = openPeriod.Id,
                CurrencyId = invoice.JournalEntry.CurrencyId,
                ExchangeRate = invoice.JournalEntry.ExchangeRate,
                ReversedFromEntryId = invoice.JournalEntry.Id,
                IsReversal = true,
                PostedAt = DateTime.UtcNow,
                PostedBy = _currentUserService?.Username ?? "System",
                CreatedAt = DateTime.UtcNow,
                Lines = invoice.JournalEntry.Lines.OrderBy(l => l.LineOrder).Select((l, idx) => new JournalEntryLine
                {
                    AccountId = l.AccountId,
                    VendorId = l.VendorId,
                    CostCenterId = l.CostCenterId,
                    DebitAmount = l.CreditAmount,
                    CreditAmount = l.DebitAmount,
                    BaseDebitAmount = l.BaseCreditAmount,
                    BaseCreditAmount = l.BaseDebitAmount,
                    Description = $"عكس: {l.Description}",
                    LineOrder = idx + 1
                }).ToList()
            };
            _context.JournalEntries.Add(revJe);
            await PartyBalanceService.ApplyJournalEntryToPartiesAsync(_context, revJe, isReversal: false, "PurchaseInvoice-Cancel", cancellationToken);
        }

        invoice.Status = PurchaseInvoiceStatus.Cancelled;
        invoice.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}

public class DeletePurchaseInvoiceCommandHandler : IRequestHandler<DeletePurchaseInvoiceCommand, bool>
{
    private readonly IERPDbContext _context;

    public DeletePurchaseInvoiceCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(DeletePurchaseInvoiceCommand request, CancellationToken cancellationToken)
    {
        var invoice = await _context.PurchaseInvoices
            .Include(i => i.Lines)
            .FirstOrDefaultAsync(i => i.Id == request.Id, cancellationToken)
            ?? throw new Exception("فاتورة المشتريات غير موجودة.");

        if (invoice.Status != PurchaseInvoiceStatus.Draft)
            throw new Exception("لا يمكن حذف سوى فواتير المشتريات المسودة.");

        _context.PurchaseInvoiceLines.RemoveRange(invoice.Lines);
        _context.PurchaseInvoices.Remove(invoice);
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
