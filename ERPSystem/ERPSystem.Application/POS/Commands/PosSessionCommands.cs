using ERPSystem.Application.Accounting.Services;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.POS.DTOs;
using ERPSystem.Domain.POS.Entities;
using ERPSystem.Domain.POS.Enums;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using ERPSystem.Domain.Sales.Entities;
using System.Collections.Generic;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.POS.Commands;

// 1. فتح الوردية
public class OpenSessionCommand : IRequest<int>
{
    public int PosConfigId { get; set; }
    public int OpenedByUserId { get; set; }
    public decimal OpeningBalance { get; set; }
}

public class OpenSessionCommandHandler : IRequestHandler<OpenSessionCommand, int>
{
    private readonly IERPDbContext _context;
    public OpenSessionCommandHandler(IERPDbContext context) => _context = context;

    public async Task<int> Handle(OpenSessionCommand request, CancellationToken cancellationToken)
    {
        // 1. التأكد من أن نقطة البيع مفعلة
        var config = await _context.PosConfigs.FindAsync(new object[] { request.PosConfigId }, cancellationToken)
            ?? throw new Exception("نقطة البيع غير موجودة.");

        if (!config.IsActive)
            throw new Exception("نقطة البيع هذه غير مفعلة.");

        // 2. التأكد من عدم وجود وردية مفتوحة لنفس نقطة البيع
        if (await _context.PosSessions.AnyAsync(s => s.PosConfigId == request.PosConfigId && s.Status == PosSessionStatus.Open, cancellationToken))
            throw new Exception("توجد وردية مفتوحة بالفعل لنقطة البيع هذه.");

        // 3. التأكد من عدم وجود وردية مفتوحة لنفس الكاشير
        if (await _context.PosSessions.AnyAsync(s => s.OpenedByUserId == request.OpenedByUserId && s.Status == PosSessionStatus.Open, cancellationToken))
            throw new Exception("لديك وردية مفتوحة بالفعل في نقطة بيع أخرى. يرجى إغلاقها أولاً.");

        // 4. توليد رقم الوردية
        var todayStr = DateTime.Today.ToString("yyyyMMdd");
        var count = await _context.PosSessions.CountAsync(s => s.SessionNumber.StartsWith($"SESS-{todayStr}"), cancellationToken);
        var sessionNumber = $"SESS-{todayStr}-{(count + 1):D3}";

        var session = new PosSession
        {
            SessionNumber = sessionNumber,
            PosConfigId = request.PosConfigId,
            OpenedByUserId = request.OpenedByUserId,
            OpenedAt = DateTime.UtcNow,
            OpeningBalance = request.OpeningBalance,
            Status = PosSessionStatus.Open,
            IsSynced = true,
            CreatedAt = DateTime.UtcNow
        };

        _context.PosSessions.Add(session);
        await _context.SaveChangesAsync(cancellationToken);
        return session.Id;
    }
}

// 2. إغلاق مؤقت (جرد الكاشير)
public class SoftCloseSessionCommand : IRequest<bool>
{
    public int SessionId { get; set; }
    public decimal ClosingBalance { get; set; }
    public string? DifferenceNotes { get; set; }
}

public class SoftCloseSessionCommandHandler : IRequestHandler<SoftCloseSessionCommand, bool>
{
    private readonly IERPDbContext _context;
    public SoftCloseSessionCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(SoftCloseSessionCommand request, CancellationToken cancellationToken)
    {
        var session = await _context.PosSessions
            .Include(s => s.Orders).ThenInclude(o => o.Payments).ThenInclude(p => p.PaymentMethod)
            .Include(s => s.CashMovements)
            .FirstOrDefaultAsync(s => s.Id == request.SessionId, cancellationToken)
            ?? throw new Exception("الوردية غير موجودة.");

        if (session.Status != PosSessionStatus.Open)
            throw new Exception("الوردية ليست مفتوحة لتتمكن من إغلاقها.");

        // جلب جميع مدفوعات هذه الوردية من قاعدة البيانات
        var sessionPayments = await _context.PosPayments
            .Include(p => p.PaymentMethod)
            .Where(p => p.SessionId == session.Id)
            .ToListAsync(cancellationToken);

        // حساب المبيعات النقدية الفعلية في هذه الوردية
        var cashSales = sessionPayments
            .Where(p => p.Type == PosPaymentType.Payment && p.PaymentMethod.Type == PaymentMethodType.Cash)
            .Sum(p => p.Amount);

        // حساب المرتجعات النقدية
        var cashRefunds = sessionPayments
            .Where(p => p.Type == PosPaymentType.Refund && p.PaymentMethod.Type == PaymentMethodType.Cash)
            .Sum(p => p.Amount);

        // حساب تحصيلات الديون النقدية
        var cashDebtCollections = sessionPayments
            .Where(p => p.Type == PosPaymentType.DebtCollection && p.PaymentMethod.Type == PaymentMethodType.Cash)
            .Sum(p => p.Amount);

        // حساب حركات الخزينة
        var cashIn = session.CashMovements.Where(m => m.Type == PosCashMovementType.CashIn).Sum(m => m.Amount);
        var cashOut = session.CashMovements.Where(m => m.Type == PosCashMovementType.CashOut || m.Type == PosCashMovementType.PettyCash).Sum(m => m.Amount);
        var cashDrop = session.CashMovements.Where(m => m.Type == PosCashMovementType.CashDrop).Sum(m => m.Amount);

        // الرصيد الدفتري المتوقع = العهدة الافتتاحية + المبيعات نقدية - المرتجعات نقدية + تحصيل ديون نقدية + إدخال نقدية - سحوبات/نثريات نقدية - توريد نقدية
        var expectedBalance = session.OpeningBalance + cashSales - cashRefunds + cashDebtCollections + cashIn - cashOut - cashDrop;

        var difference = request.ClosingBalance - expectedBalance;

        session.ClosingBalance = request.ClosingBalance;
        session.ExpectedBalance = expectedBalance;
        session.Difference = difference;
        session.DifferenceNotes = request.DifferenceNotes;
        session.Status = PosSessionStatus.SoftClosed;
        session.ClosedAt = DateTime.UtcNow;
        session.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}

// 3. إغلاق نهائي وترحيل محاسبي (من المشرف / المدير)
public class HardCloseSessionCommand : IRequest<bool>
{
    public int SessionId { get; set; }
    public int ClosedByUserId { get; set; }
}

public class HardCloseSessionCommandHandler : IRequestHandler<HardCloseSessionCommand, bool>
{
    private readonly IERPDbContext _context;
    public HardCloseSessionCommandHandler(IERPDbContext context) => _context = context;

    private class AccountsRoute
    {
        public int RevenueAccountId { get; set; }
        public int CostOfGoodsAccountId { get; set; }
        public int InventoryAccountId { get; set; }
        public int TaxAccountId { get; set; }
    }

    private static readonly SemaphoreSlim _jeLock = new SemaphoreSlim(1, 1);

    public async Task<bool> Handle(HardCloseSessionCommand request, CancellationToken cancellationToken)
    {
        await _jeLock.WaitAsync(cancellationToken);
        var useTx = _context.Database.ProviderName != "Microsoft.EntityFrameworkCore.InMemory" && _context.Database.CurrentTransaction == null;
        await using var tx = useTx ? await _context.Database.BeginTransactionAsync(cancellationToken) : null;
        try
        {
        var session = await _context.PosSessions
            .Include(s => s.PosConfig).ThenInclude(pc => pc.Safe)
            .Include(s => s.PosConfig).ThenInclude(pc => pc.Branch)
            .Include(s => s.PosConfig).ThenInclude(pc => pc.PaymentMethods).ThenInclude(pm => pm.Bank)
            .Include(s => s.CashMovements)
            .Include(s => s.Orders).ThenInclude(o => o.Payments).ThenInclude(p => p.PaymentMethod)
            .Include(s => s.Orders).ThenInclude(o => o.Lines).ThenInclude(l => l.Item)
            .Include(s => s.Orders).ThenInclude(o => o.Customer).ThenInclude(c => c!.LinkedVendor)
            .FirstOrDefaultAsync(s => s.Id == request.SessionId, cancellationToken)
            ?? throw new Exception("الوردية غير موجودة.");

        if (session.Status != PosSessionStatus.SoftClosed)
            throw new Exception("يجب إغلاق الوردية مؤقتاً (جرد الكاشير) أولاً قبل الإغلاق النهائي والترحيل.");

        session.ClosedByUserId = request.ClosedByUserId;
        session.Status = PosSessionStatus.HardClosed;
        session.UpdatedAt = DateTime.UtcNow;

        // تحديد مركز التكلفة والتوجيه المحاسبي المرن
        var costCenterId = session.PosConfig.Branch?.CostCenterId ?? session.PosConfig.CostCenterId;

        // Load rules and settings
        var rules = await _context.SalesPostingRules.ToListAsync(cancellationToken);
        var systemSettings = await _context.SystemSettings.ToDictionaryAsync(s => s.Key, s => s.Value, cancellationToken);

        AccountsRoute GetAccountsRoute(int branchId, int? itemId, int? categoryId)
        {
            // 1. Branch + Item
            var rule = rules.FirstOrDefault(r => r.BranchId == branchId && r.ItemId == itemId && itemId.HasValue);
            if (rule != null) return MapRule(rule);

            // 2. Item only
            rule = rules.FirstOrDefault(r => r.BranchId == null && r.ItemId == itemId && itemId.HasValue);
            if (rule != null) return MapRule(rule);

            // 3. Branch + Category
            rule = rules.FirstOrDefault(r => r.BranchId == branchId && r.ItemCategoryId == categoryId && categoryId.HasValue);
            if (rule != null) return MapRule(rule);

            // 4. Category only
            rule = rules.FirstOrDefault(r => r.BranchId == null && r.ItemCategoryId == categoryId && categoryId.HasValue);
            if (rule != null) return MapRule(rule);

            // 5. Branch only
            rule = rules.FirstOrDefault(r => r.BranchId == branchId && r.ItemId == null && r.ItemCategoryId == null);
            if (rule != null) return MapRule(rule);

            // 6. Global default rule
            rule = rules.FirstOrDefault(r => r.BranchId == null && r.ItemId == null && r.ItemCategoryId == null);
            if (rule != null) return MapRule(rule);

            // Fallbacks
            int revenueId = session.PosConfig.Branch?.RevenueAccountId ?? session.PosConfig.RevenueAccountId ?? ParseInt(systemSettings.GetValueOrDefault("POSRevenueAccountId") ?? systemSettings.GetValueOrDefault("RevenueAccountId"));
            int cogsId = session.PosConfig.Branch?.CostOfGoodsAccountId ?? session.PosConfig.CostOfGoodsAccountId ?? ParseInt(systemSettings.GetValueOrDefault("COGSAccountId"));
            int invId = session.PosConfig.Branch?.InventoryAccountId ?? session.PosConfig.InventoryAccountId ?? ParseInt(systemSettings.GetValueOrDefault("InventoryAccountId"));
            int taxId = session.PosConfig.Branch?.TaxAccountId ?? session.PosConfig.TaxAccountId ?? ParseInt(systemSettings.GetValueOrDefault("POSTaxAccountId") ?? systemSettings.GetValueOrDefault("TaxAccountId"));

            return new AccountsRoute
            {
                RevenueAccountId = revenueId,
                CostOfGoodsAccountId = cogsId,
                InventoryAccountId = invId,
                TaxAccountId = taxId
            };
        }

        AccountsRoute MapRule(SalesPostingRule rule)
        {
            return new AccountsRoute
            {
                RevenueAccountId = rule.RevenueAccountId,
                CostOfGoodsAccountId = rule.CostOfGoodsAccountId,
                InventoryAccountId = rule.InventoryAccountId,
                TaxAccountId = rule.TaxAccountId ?? rule.RevenueAccountId
            };
        }

        int ParseInt(string? val)
        {
            return int.TryParse(val, out var res) ? res : 0;
        }

        var receivableAccountId = session.PosConfig.Branch?.CustomerReceivableAccountId 
            ?? session.PosConfig.CustomerReceivableAccountId 
            ?? ParseInt(systemSettings.GetValueOrDefault("CustomerReceivableAccountId") ?? systemSettings.GetValueOrDefault("DefaultCustomerAccountId"));

        if (receivableAccountId == 0)
        {
            throw new Exception("حساب ذمم العملاء غير معرف في الفرع أو إعدادات نقطة البيع أو النظام.");
        }

        var fractionDigits = await AccountingTreeHelper.GetCurrencyFractionDigitsAsync(_context, cancellationToken);

        // ==========================================
        // 1. توليد القيد المحاسبي المجمع للوردية
        // ==========================================
        
        // جلب العملة الأساسية والفترة المالية المفتوحة
        var baseCurr = await _context.Currencies.FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken)
            ?? throw new Exception("العملة الأساسية غير معرفة.");
        var fiscalPeriod = await AccountingTreeHelper.GetOpenFiscalPeriodAsync(_context, DateTime.Today, cancellationToken);

        // حساب إجمالي المبيعات، المرتجعات، الضرائب، الخصومات ديناميكياً
        var salesOrders = session.Orders.Where(o => o.Status == PosOrderStatus.Completed && (o.Type == PosOrderType.Sale || o.Type == PosOrderType.CreditSale)).ToList();
        var refundOrders = session.Orders.Where(o => o.Status == PosOrderStatus.Completed && o.Type == PosOrderType.Refund).ToList();

        var revenueAmounts = new Dictionary<int, decimal>();
        var taxAmounts = new Dictionary<int, decimal>();
        var discountAmounts = new Dictionary<int, decimal>();
        var cogsAmounts = new Dictionary<int, decimal>();
        var inventoryAmounts = new Dictionary<int, decimal>();

        // Default discount account fallback
        var discountAccountId = session.PosConfig.Branch?.DiscountAccountId 
            ?? session.PosConfig.DiscountAccountId 
            ?? ParseInt(systemSettings.GetValueOrDefault("DiscountAccountId"));

        void AccumulateOrder(PosOrder order, int sign)
        {
            var isTaxInclusive = order.TaxAmount > 0m &&
                Math.Abs(order.TotalAmount - (order.SubTotal - order.DiscountAmount)) < 0.05m;

            var linesList = order.Lines.ToList();
            var linesTaxSum = linesList.Sum(l => l.TaxAmount);
            var linesBaseSum = linesList.Sum(l => Math.Max(0m, l.LineTotal - l.DiscountAmount));
            decimal allocatedLegacyTax = 0m;

            decimal lineDiscountsSum = 0m;
            for (int i = 0; i < linesList.Count; i++)
            {
                var line = linesList[i];
                var route = GetAccountsRoute(session.PosConfig.BranchId ?? 0, line.ItemId, line.Item?.CategoryId);

                var lineGross = line.Quantity * line.UnitPrice;
                var lineDiscount = line.DiscountAmount;
                lineDiscountsSum += lineDiscount;

                decimal lineTax = line.TaxAmount;
                if (linesTaxSum == 0m && order.TaxAmount > 0m)
                {
                    if (i == linesList.Count - 1)
                        lineTax = order.TaxAmount - allocatedLegacyTax;
                    else if (linesBaseSum > 0m)
                    {
                        lineTax = Math.Round(order.TaxAmount * (Math.Max(0m, line.LineTotal - line.DiscountAmount) / linesBaseSum), 4, MidpointRounding.AwayFromZero);
                        allocatedLegacyTax += lineTax;
                    }
                }

                var lineCost = line.Quantity * line.UnitCost;
                var baseRev = discountAccountId > 0 ? lineGross : (lineGross - lineDiscount);
                var creditedRev = isTaxInclusive ? (baseRev - lineTax) : baseRev;

                if (creditedRev != 0)
                {
                    if (route.RevenueAccountId <= 0)
                        throw new Exception($"حساب إيرادات المبيعات غير محدد للصنف {line.ItemNameAr}. يرجى إعداده في نقطة البيع أو الفرع أو قواعد التوجيه.");
                    revenueAmounts[route.RevenueAccountId] = revenueAmounts.GetValueOrDefault(route.RevenueAccountId) + (sign * creditedRev);
                }
                if (lineTax != 0)
                {
                    if (route.TaxAccountId <= 0)
                        throw new Exception($"حساب ضريبة المبيعات غير محدد للصنف {line.ItemNameAr}.");
                    taxAmounts[route.TaxAccountId] = taxAmounts.GetValueOrDefault(route.TaxAccountId) + (sign * lineTax);
                }
                if (lineDiscount != 0 && discountAccountId > 0)
                {
                    discountAmounts[discountAccountId] = discountAmounts.GetValueOrDefault(discountAccountId) + (sign * lineDiscount);
                }
                if (lineCost != 0)
                {
                    if (route.CostOfGoodsAccountId <= 0 || route.InventoryAccountId <= 0)
                        throw new Exception($"حساب التكلفة أو المخزون غير محدد للصنف {line.ItemNameAr}.");
                    cogsAmounts[route.CostOfGoodsAccountId] = cogsAmounts.GetValueOrDefault(route.CostOfGoodsAccountId) + (sign * lineCost);
                    inventoryAmounts[route.InventoryAccountId] = inventoryAmounts.GetValueOrDefault(route.InventoryAccountId) + (sign * lineCost);
                }
            }

            var headerExtraDiscount = order.DiscountAmount - lineDiscountsSum;
            if (headerExtraDiscount != 0)
            {
                if (discountAccountId > 0)
                {
                    discountAmounts[discountAccountId] = discountAmounts.GetValueOrDefault(discountAccountId) + (sign * headerExtraDiscount);
                }
                else
                {
                    var fallbackRevId = GetAccountsRoute(session.PosConfig.BranchId ?? 0, null, null).RevenueAccountId;
                    if (fallbackRevId <= 0)
                        throw new Exception("حساب إيرادات المبيعات الافتراضي غير محدد.");
                    revenueAmounts[fallbackRevId] = revenueAmounts.GetValueOrDefault(fallbackRevId) - (sign * headerExtraDiscount);
                }
            }
        }

        foreach (var order in salesOrders) AccumulateOrder(order, +1);
        foreach (var order in refundOrders) AccumulateOrder(order, -1);

        // جلب جميع مدفوعات هذه الوردية من قاعدة البيانات
        var dbPayments = await _context.PosPayments
            .Include(p => p.Order).ThenInclude(o => o.Customer).ThenInclude(c => c!.LinkedVendor)
            .Include(p => p.PaymentMethod).ThenInclude(pm => pm.Safe)
            .Include(p => p.PaymentMethod).ThenInclude(pm => pm.Bank)
            .Where(p => p.SessionId == session.Id)
            .ToListAsync(cancellationToken);

        // تجميع المدفوعات المستلمة بالوردية حسب الحساب المحاسبي مع استثناء الآجل والمقاصة (تُعالج بشكل منفصل)
        var bankFeesAccountId = ParseInt(systemSettings.GetValueOrDefault("BankFeesAccountId") ?? systemSettings.GetValueOrDefault("PaymentAdjustmentAccountId"));
        var paymentAdjustmentFees = 0m;

        var allPayments = dbPayments
            .Where(p => p.PaymentMethod.Type != PaymentMethodType.Credit && !p.PaymentMethod.Code.Equals("CLEARING", StringComparison.OrdinalIgnoreCase))
            .GroupBy(p => {
                var configMethod = session.PosConfig.PaymentMethods
                    .FirstOrDefault(pm => pm.PaymentMethodId == p.PaymentMethodId);
                
                if (configMethod != null && configMethod.BankId.HasValue && configMethod.Bank != null)
                {
                    return configMethod.Bank.AccountId;
                }

                if (p.PaymentMethod.UseIntermediaryAccount && p.PaymentMethod.IntermediaryAccountId.HasValue)
                {
                    return p.PaymentMethod.IntermediaryAccountId.Value;
                }
                if (p.PaymentMethod.AccountId.HasValue) return p.PaymentMethod.AccountId.Value;
                if (p.PaymentMethod.Safe != null) return p.PaymentMethod.Safe.AccountId;
                if (p.PaymentMethod.Bank != null) return p.PaymentMethod.Bank.AccountId;
                if (session.PosConfig.Safe != null) return session.PosConfig.Safe.AccountId;
                return 0;
            })
            .Select(g =>
            {
                decimal netAmount = 0m;
                foreach (var p in g)
                {
                    var signedAmt = p.Type == PosPaymentType.Refund ? -p.Amount : p.Amount;
                    if (bankFeesAccountId > 0 && p.PaymentMethod.AdjustmentRate != 0)
                    {
                        var fee = Math.Round(signedAmt * (p.PaymentMethod.AdjustmentRate / 100m), 4, MidpointRounding.AwayFromZero);
                        paymentAdjustmentFees += fee;
                        netAmount += (signedAmt - fee);
                    }
                    else
                    {
                        netAmount += signedAmt;
                    }
                }
                return new { AccountId = g.Key, Amount = netAmount };
            })
            .Where(g => g.Amount != 0)
            .ToList();

        if (allPayments.Any(p => p.AccountId == 0))
        {
            throw new Exception("خطأ في التهيئة المحاسبية: يرجى ربط طرق الدفع المستخدمة (نقدي/بطاقة) بحساب محاسبي أو خزينة/بنك، أو تحديد خزينة افتراضية لنقطة البيع.");
        }

        // حساب تسلسل القيود عبر AccountingTreeHelper
        var jeNumber = await AccountingTreeHelper.GetNextJournalEntryNumberAsync(_context, cancellationToken);
        var nextNum = int.TryParse(jeNumber.Split('-').LastOrDefault(), out var parsedJeNum) ? parsedJeNum : 1;
        var journalEntry = new JournalEntry
        {
            EntryNumber = jeNumber,
            EntryDate = DateTime.Today,
            Description = $"قيد مبيعات مجمع لنقاط البيع - الوردية {session.SessionNumber}",
            Reference = session.SessionNumber,
            Status = JournalEntryStatus.Posted,
            FiscalPeriodId = fiscalPeriod.Id,
            CurrencyId = baseCurr.Id,
            ExchangeRate = 1m,
            CreatedAt = DateTime.UtcNow,
            PostedAt = DateTime.UtcNow
        };

        int lineOrder = 1;

        // أسطر المدين:
        // 1. حسابات الصندوق والبنوك (المدفوعات)
        foreach (var p in allPayments)
        {
            journalEntry.Lines.Add(new JournalEntryLine
            {
                AccountId = p.AccountId,
                DebitAmount = p.Amount > 0 ? p.Amount : 0m,
                CreditAmount = p.Amount < 0 ? Math.Abs(p.Amount) : 0m,
                BaseDebitAmount = p.Amount > 0 ? p.Amount : 0m,
                BaseCreditAmount = p.Amount < 0 ? Math.Abs(p.Amount) : 0m,
                Description = $"مقبوضات مبيعات الوردية {session.SessionNumber}",
                CostCenterId = costCenterId,
                LineOrder = lineOrder++
            });
        }

        if (bankFeesAccountId > 0 && paymentAdjustmentFees != 0)
        {
            journalEntry.Lines.Add(new JournalEntryLine
            {
                AccountId = bankFeesAccountId,
                DebitAmount = paymentAdjustmentFees > 0 ? paymentAdjustmentFees : 0m,
                CreditAmount = paymentAdjustmentFees < 0 ? Math.Abs(paymentAdjustmentFees) : 0m,
                BaseDebitAmount = paymentAdjustmentFees > 0 ? paymentAdjustmentFees : 0m,
                BaseCreditAmount = paymentAdjustmentFees < 0 ? Math.Abs(paymentAdjustmentFees) : 0m,
                Description = $"عمولات تسوية طرق الدفع - الوردية {session.SessionNumber}",
                CostCenterId = costCenterId,
                LineOrder = lineOrder++
            });
        }

        // حركات الصندوق وفارق الإغلاق (إن وجدت حساباتها في إعدادات النظام)
        var posCashSafeAccountId = session.PosConfig.Safe?.AccountId ?? 0;
        var cashDiffAccountId = ParseInt(systemSettings.GetValueOrDefault("CashDifferenceAccountId") ?? systemSettings.GetValueOrDefault("CashOverShortAccountId"));
        if (posCashSafeAccountId > 0 && cashDiffAccountId > 0 && session.Difference.HasValue && session.Difference.Value != 0)
        {
            var diffAmt = session.Difference.Value; // > 0 زيادة، < 0 عجز
            journalEntry.Lines.Add(new JournalEntryLine
            {
                AccountId = posCashSafeAccountId,
                DebitAmount = diffAmt > 0 ? diffAmt : 0m,
                CreditAmount = diffAmt < 0 ? Math.Abs(diffAmt) : 0m,
                BaseDebitAmount = diffAmt > 0 ? diffAmt : 0m,
                BaseCreditAmount = diffAmt < 0 ? Math.Abs(diffAmt) : 0m,
                Description = $"{(diffAmt > 0 ? "زيادة" : "عجز")} جرد الصندوق - الوردية {session.SessionNumber}",
                CostCenterId = costCenterId,
                LineOrder = lineOrder++
            });
            journalEntry.Lines.Add(new JournalEntryLine
            {
                AccountId = cashDiffAccountId,
                DebitAmount = diffAmt < 0 ? Math.Abs(diffAmt) : 0m,
                CreditAmount = diffAmt > 0 ? diffAmt : 0m,
                BaseDebitAmount = diffAmt < 0 ? Math.Abs(diffAmt) : 0m,
                BaseCreditAmount = diffAmt > 0 ? diffAmt : 0m,
                Description = $"تسوية {(diffAmt > 0 ? "زيادة" : "عجز")} الصندوق - الوردية {session.SessionNumber}",
                CostCenterId = costCenterId,
                LineOrder = lineOrder++
            });
        }

        var pettyCashAccountId = ParseInt(systemSettings.GetValueOrDefault("PettyCashAccountId"));
        var mainSafeAccountId = ParseInt(systemSettings.GetValueOrDefault("MainSafeAccountId"));
        if (posCashSafeAccountId > 0 && session.CashMovements != null && session.CashMovements.Any())
        {
            var netCashOut = session.CashMovements
                .Where(m => m.Type == PosCashMovementType.CashOut || m.Type == PosCashMovementType.PettyCash)
                .Sum(m => m.Amount);
            if (netCashOut > 0 && pettyCashAccountId > 0)
            {
                journalEntry.Lines.Add(new JournalEntryLine
                {
                    AccountId = pettyCashAccountId,
                    DebitAmount = netCashOut,
                    BaseDebitAmount = netCashOut,
                    Description = $"مصروفات/نثريات صندوق الوردية {session.SessionNumber}",
                    CostCenterId = costCenterId,
                    LineOrder = lineOrder++
                });
                journalEntry.Lines.Add(new JournalEntryLine
                {
                    AccountId = posCashSafeAccountId,
                    CreditAmount = netCashOut,
                    BaseCreditAmount = netCashOut,
                    Description = $"صرف نقدية من صندوق الوردية {session.SessionNumber}",
                    CostCenterId = costCenterId,
                    LineOrder = lineOrder++
                });
            }

            var netDropAndIn = session.CashMovements.Where(m => m.Type == PosCashMovementType.CashDrop).Sum(m => m.Amount)
                - session.CashMovements.Where(m => m.Type == PosCashMovementType.CashIn).Sum(m => m.Amount);
            if (netDropAndIn != 0 && mainSafeAccountId > 0 && mainSafeAccountId != posCashSafeAccountId)
            {
                var absTransfer = Math.Abs(netDropAndIn);
                journalEntry.Lines.Add(new JournalEntryLine
                {
                    AccountId = netDropAndIn > 0 ? mainSafeAccountId : posCashSafeAccountId,
                    DebitAmount = absTransfer,
                    BaseDebitAmount = absTransfer,
                    Description = $"توريد/تغذية نقدية للوردية {session.SessionNumber}",
                    CostCenterId = costCenterId,
                    LineOrder = lineOrder++
                });
                journalEntry.Lines.Add(new JournalEntryLine
                {
                    AccountId = netDropAndIn > 0 ? posCashSafeAccountId : mainSafeAccountId,
                    CreditAmount = absTransfer,
                    BaseCreditAmount = absTransfer,
                    Description = $"تحويل نقدية الوردية {session.SessionNumber}",
                    CostCenterId = costCenterId,
                    LineOrder = lineOrder++
                });
            }
        }

        // 2.0 مدفوعات المقاصة المتقاطعة (تُخصم من رصيد المورد المرتبط بالعميل)
        var vendorPayableAccountId = ParseInt(systemSettings.GetValueOrDefault("VendorPayableAccountId") ?? systemSettings.GetValueOrDefault("DefaultVendorAccountId"));
        var clearingByVendor = dbPayments
            .Where(p => p.PaymentMethod.Code.Equals("CLEARING", StringComparison.OrdinalIgnoreCase)
                     && p.Order?.Customer?.LinkedVendorId != null)
            .GroupBy(p => p.Order.Customer!.LinkedVendorId!.Value)
            .Select(g => new
            {
                VendorId = g.Key,
                Amount = g.Sum(p => p.Type == PosPaymentType.Refund ? -p.Amount : p.Amount)
            })
            .Where(g => g.Amount != 0)
            .ToList();

        foreach (var clr in clearingByVendor)
        {
            var vendor = await _context.Vendors.FindAsync(new object[] { clr.VendorId }, cancellationToken)
                ?? throw new Exception($"المورد المرتبط رقم {clr.VendorId} غير موجود.");
            var vendorAccId = (vendor.AccountId is > 0) ? vendor.AccountId.Value : vendorPayableAccountId;
            if (vendorAccId <= 0)
                throw new Exception($"حساب ذمم المورد {vendor.NameAr} غير محدد لإتمام قيد المقاصة.");

            journalEntry.Lines.Add(new JournalEntryLine
            {
                AccountId = vendorAccId,
                VendorId = vendor.Id,
                DebitAmount = clr.Amount > 0 ? clr.Amount : 0m,
                CreditAmount = clr.Amount < 0 ? Math.Abs(clr.Amount) : 0m,
                BaseDebitAmount = clr.Amount > 0 ? clr.Amount : 0m,
                BaseCreditAmount = clr.Amount < 0 ? Math.Abs(clr.Amount) : 0m,
                Description = $"مقاصة متقاطعة الوردية {session.SessionNumber} - المورد: {vendor.NameAr}",
                CostCenterId = costCenterId,
                LineOrder = lineOrder++
            });
        }

        // 2. حساب ذمم العملاء لكل عميل بشكل منفصل
        var creditSalesByCustomer = salesOrders
            .Where(o => o.Type == PosOrderType.CreditSale && o.CustomerId.HasValue)
            .GroupBy(o => o.CustomerId!.Value)
            .ToDictionary(g => g.Key, g => g.Sum(o => o.RemainingAmount));

        var creditRefundsByCustomer = refundOrders
            .Where(o => o.CustomerId.HasValue && o.RemainingAmount > 0m)
            .GroupBy(o => o.CustomerId!.Value)
            .ToDictionary(g => g.Key, g => g.Sum(o => o.RemainingAmount));

        var collectionsByCustomer = dbPayments
            .Where(p => p.Type == PosPaymentType.DebtCollection && p.Order != null && p.Order.CustomerId.HasValue)
            .GroupBy(p => p.Order.CustomerId!.Value)
            .ToDictionary(g => g.Key, g => g.Sum(p => p.Amount));

        var allCustomerIds = creditSalesByCustomer.Keys
            .Union(creditRefundsByCustomer.Keys)
            .Union(collectionsByCustomer.Keys)
            .ToList();

        foreach (var custId in allCustomerIds)
        {
            var salesAmt = creditSalesByCustomer.GetValueOrDefault(custId, 0m);
            var refundAmt = creditRefundsByCustomer.GetValueOrDefault(custId, 0m);
            var collAmt = collectionsByCustomer.GetValueOrDefault(custId, 0m);
            
            var netCustReceivables = salesAmt - refundAmt - collAmt;
            if (netCustReceivables != 0)
            {
                var customer = await _context.Customers.FindAsync(new object[] { custId }, cancellationToken);
                var customerName = customer?.NameAr ?? $"العميل رقم {custId}";
                var custAccId = (customer?.AccountId is > 0) ? customer.AccountId.Value : receivableAccountId;

                journalEntry.Lines.Add(new JournalEntryLine
                {
                    AccountId = custAccId,
                    CustomerId = custId,
                    DebitAmount = netCustReceivables > 0 ? netCustReceivables : 0m,
                    CreditAmount = netCustReceivables < 0 ? Math.Abs(netCustReceivables) : 0m,
                    BaseDebitAmount = netCustReceivables > 0 ? netCustReceivables : 0m,
                    BaseCreditAmount = netCustReceivables < 0 ? Math.Abs(netCustReceivables) : 0m,
                    Description = $"مبيعات آجلة/تحصيلات الوردية {session.SessionNumber} - العميل: {customerName}",
                    CostCenterId = costCenterId,
                    LineOrder = lineOrder++
                });
            }
        }

        // 3. حساب الخصومات الممنوحة لكل حساب خصم
        foreach (var entry in discountAmounts.Where(e => e.Value != 0))
        {
            journalEntry.Lines.Add(new JournalEntryLine
            {
                AccountId = entry.Key,
                DebitAmount = entry.Value > 0 ? entry.Value : 0m,
                CreditAmount = entry.Value < 0 ? Math.Abs(entry.Value) : 0m,
                BaseDebitAmount = entry.Value > 0 ? entry.Value : 0m,
                BaseCreditAmount = entry.Value < 0 ? Math.Abs(entry.Value) : 0m,
                Description = $"صافي الخصومات الممنوحة الوردية {session.SessionNumber}",
                CostCenterId = costCenterId,
                LineOrder = lineOrder++
            });
        }

        // أسطر الدائن:
        // 4. حساب الإيرادات لكل حساب إيراد
        foreach (var entry in revenueAmounts.Where(e => e.Value != 0))
        {
            journalEntry.Lines.Add(new JournalEntryLine
            {
                AccountId = entry.Key,
                DebitAmount = entry.Value < 0 ? Math.Abs(entry.Value) : 0m,
                CreditAmount = entry.Value > 0 ? entry.Value : 0m,
                BaseDebitAmount = entry.Value < 0 ? Math.Abs(entry.Value) : 0m,
                BaseCreditAmount = entry.Value > 0 ? entry.Value : 0m,
                Description = $"صافي إيرادات مبيعات الوردية {session.SessionNumber}",
                CostCenterId = costCenterId,
                LineOrder = lineOrder++
            });
        }

        // 5. حساب الضريبة لكل حساب ضريبة
        foreach (var entry in taxAmounts.Where(e => e.Value != 0))
        {
            journalEntry.Lines.Add(new JournalEntryLine
            {
                AccountId = entry.Key,
                DebitAmount = entry.Value < 0 ? Math.Abs(entry.Value) : 0m,
                CreditAmount = entry.Value > 0 ? entry.Value : 0m,
                BaseDebitAmount = entry.Value < 0 ? Math.Abs(entry.Value) : 0m,
                BaseCreditAmount = entry.Value > 0 ? entry.Value : 0m,
                Description = $"صافي ضريبة مبيعات الوردية {session.SessionNumber}",
                CostCenterId = costCenterId,
                LineOrder = lineOrder++
            });
        }

        // موازنة القيد وتدقيقه
        var jeTotalDebit = journalEntry.Lines.Sum(l => l.DebitAmount);
        var jeTotalCredit = journalEntry.Lines.Sum(l => l.CreditAmount);

        if (Math.Round(jeTotalDebit, fractionDigits) != Math.Round(jeTotalCredit, fractionDigits))
        {
            var diff = jeTotalDebit - jeTotalCredit;
            if (Math.Abs(diff) > 0.10m)
            {
                throw new Exception($"فشل موازنة قيد الوردية {session.SessionNumber}: إجمالي المدين ({jeTotalDebit:N3}) لا يساوي الدائن ({jeTotalCredit:N3}). يرجى مراجعة إعدادات الضرائب أو طرق الدفع.");
            }
            var revLine = journalEntry.Lines.FirstOrDefault(l => revenueAmounts.ContainsKey(l.AccountId));
            if (revLine != null)
            {
                if (revLine.CreditAmount + diff >= 0m && revLine.DebitAmount == 0m)
                {
                    revLine.CreditAmount += diff;
                }
                else if (revLine.DebitAmount - diff >= 0m && revLine.CreditAmount == 0m)
                {
                    revLine.DebitAmount -= diff;
                }
                revLine.BaseCreditAmount = revLine.CreditAmount;
                revLine.BaseDebitAmount = revLine.DebitAmount;
            }
        }

        _context.JournalEntries.Add(journalEntry);
        await PartyBalanceService.ApplyJournalEntryToPartiesAsync(_context, journalEntry, isReversal: false, "POS", cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);

        session.JournalEntryId = journalEntry.Id;

        // ==========================================
        // 2. توليد قيد التكلفة (COGS) المنفصل
        // ==========================================
        var totalCogsSum = cogsAmounts.Values.Sum();
        if (totalCogsSum != 0)
        {
            nextNum++;
            var cogsJeNumber = $"JE-{nextNum:D6}";
            var cogsJournalEntry = new JournalEntry
            {
                EntryNumber = cogsJeNumber,
                EntryDate = DateTime.Today,
                Description = $"قيد تكلفة البضاعة المباعة للوردية {session.SessionNumber}",
                Reference = session.SessionNumber,
                Status = JournalEntryStatus.Posted,
                FiscalPeriodId = fiscalPeriod.Id,
                CurrencyId = baseCurr.Id,
                ExchangeRate = 1m,
                CreatedAt = DateTime.UtcNow,
                PostedAt = DateTime.UtcNow
            };

            int cogsLineOrder = 1;

            // Debit: COGS accounts
            foreach (var entry in cogsAmounts.Where(e => e.Value != 0))
            {
                cogsJournalEntry.Lines.Add(new JournalEntryLine
                {
                    AccountId = entry.Key,
                    DebitAmount = entry.Value > 0 ? entry.Value : 0m,
                    CreditAmount = entry.Value < 0 ? Math.Abs(entry.Value) : 0m,
                    BaseDebitAmount = entry.Value > 0 ? entry.Value : 0m,
                    BaseCreditAmount = entry.Value < 0 ? Math.Abs(entry.Value) : 0m,
                    Description = $"تكلفة مبيعات الوردية {session.SessionNumber}",
                    CostCenterId = costCenterId,
                    LineOrder = cogsLineOrder++
                });
            }

            // Credit: Inventory accounts
            foreach (var entry in inventoryAmounts.Where(e => e.Value != 0))
            {
                cogsJournalEntry.Lines.Add(new JournalEntryLine
                {
                    AccountId = entry.Key,
                    DebitAmount = entry.Value < 0 ? Math.Abs(entry.Value) : 0m,
                    CreditAmount = entry.Value > 0 ? entry.Value : 0m,
                    BaseDebitAmount = entry.Value < 0 ? Math.Abs(entry.Value) : 0m,
                    BaseCreditAmount = entry.Value > 0 ? entry.Value : 0m,
                    Description = $"مخزون مبيعات الوردية {session.SessionNumber}",
                    CostCenterId = costCenterId,
                    LineOrder = cogsLineOrder++
                });
            }

            _context.JournalEntries.Add(cogsJournalEntry);
            await _context.SaveChangesAsync(cancellationToken);
            session.CogsJournalEntryId = cogsJournalEntry.Id;
        }

        await _context.SaveChangesAsync(cancellationToken);
        if (tx != null) await tx.CommitAsync(cancellationToken);
        return true;
        }
        finally
        {
            _jeLock.Release();
        }
    }
}

// 4. إعادة فتح وردية مغلقة مؤقتاً
public class ReopenSessionCommand : IRequest<bool>
{
    public int SessionId { get; set; }
}

public class ReopenSessionCommandHandler : IRequestHandler<ReopenSessionCommand, bool>
{
    private readonly IERPDbContext _context;
    public ReopenSessionCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(ReopenSessionCommand request, CancellationToken cancellationToken)
    {
        var session = await _context.PosSessions
            .FirstOrDefaultAsync(s => s.Id == request.SessionId, cancellationToken)
            ?? throw new Exception("الوردية غير موجودة.");

        if (session.Status != PosSessionStatus.SoftClosed)
            throw new Exception("يمكن فقط إعادة فتح الورديات المغلقة مؤقتاً.");

        session.Status = PosSessionStatus.Open;
        session.ClosingBalance = null;
        session.ExpectedBalance = null;
        session.Difference = null;
        session.DifferenceNotes = null;
        session.ClosedAt = null;
        session.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}

// 5. استرجاع الترحيل النهائي لوردية مغلقة نهائياً (حذف القيود)
public class RevertHardCloseSessionCommand : IRequest<bool>
{
    public int SessionId { get; set; }
}

public class RevertHardCloseSessionCommandHandler : IRequestHandler<RevertHardCloseSessionCommand, bool>
{
    private readonly IERPDbContext _context;
    private static readonly SemaphoreSlim _revertLock = new(1, 1);
    public RevertHardCloseSessionCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(RevertHardCloseSessionCommand request, CancellationToken cancellationToken)
    {
        await _revertLock.WaitAsync(cancellationToken);
        try
        {
            var session = await _context.PosSessions
                .FirstOrDefaultAsync(s => s.Id == request.SessionId, cancellationToken)
                ?? throw new Exception("الوردية غير موجودة.");

            if (session.Status != PosSessionStatus.HardClosed)
                throw new Exception("الوردية ليست مغلقة نهائياً ليتم استرجاع الإغلاق.");

            // 1. حذف قيد مبيعات الوردية
            if (session.JournalEntryId.HasValue)
            {
                var je = await _context.JournalEntries
                    .Include(j => j.Lines)
                    .FirstOrDefaultAsync(j => j.Id == session.JournalEntryId.Value, cancellationToken);
                if (je != null)
                {
                    await AccountingTreeHelper.GetOpenFiscalPeriodAsync(_context, je.EntryDate, cancellationToken);
                    if (je.Status == JournalEntryStatus.Posted)
                    {
                        await PartyBalanceService.ApplyJournalEntryToPartiesAsync(_context, je, isReversal: true, "POS-Revert", cancellationToken);
                    }
                    _context.JournalEntryLines.RemoveRange(je.Lines);
                    _context.JournalEntries.Remove(je);
                }
                session.JournalEntryId = null;
            }

            // 2. حذف قيد تكلفة المبيعات (COGS)
            if (session.CogsJournalEntryId.HasValue)
            {
                var cogsJe = await _context.JournalEntries
                    .Include(j => j.Lines)
                    .FirstOrDefaultAsync(j => j.Id == session.CogsJournalEntryId.Value, cancellationToken);
                if (cogsJe != null)
                {
                    await AccountingTreeHelper.GetOpenFiscalPeriodAsync(_context, cogsJe.EntryDate, cancellationToken);
                    _context.JournalEntryLines.RemoveRange(cogsJe.Lines);
                    _context.JournalEntries.Remove(cogsJe);
                }
                session.CogsJournalEntryId = null;
            }

            session.Status = PosSessionStatus.SoftClosed;
            session.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync(cancellationToken);
            return true;
        }
        finally
        {
            _revertLock.Release();
        }
    }
}
