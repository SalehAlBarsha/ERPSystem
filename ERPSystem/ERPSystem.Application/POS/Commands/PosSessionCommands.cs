using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.POS.DTOs;
using ERPSystem.Domain.POS.Entities;
using ERPSystem.Domain.POS.Enums;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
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

    private static readonly SemaphoreSlim _jeLock = new SemaphoreSlim(1, 1);

    public async Task<bool> Handle(HardCloseSessionCommand request, CancellationToken cancellationToken)
    {
        await _jeLock.WaitAsync(cancellationToken);
        try
        {
        var session = await _context.PosSessions
            .Include(s => s.PosConfig).ThenInclude(pc => pc.Safe)
            .Include(s => s.PosConfig).ThenInclude(pc => pc.Branch)
            .Include(s => s.PosConfig).ThenInclude(pc => pc.PaymentMethods).ThenInclude(pm => pm.Bank)
            .Include(s => s.Orders).ThenInclude(o => o.Payments).ThenInclude(p => p.PaymentMethod)
            .Include(s => s.Orders).ThenInclude(o => o.Lines)
            .FirstOrDefaultAsync(s => s.Id == request.SessionId, cancellationToken)
            ?? throw new Exception("الوردية غير موجودة.");

        if (session.Status != PosSessionStatus.SoftClosed)
            throw new Exception("يجب إغلاق الوردية مؤقتاً (جرد الكاشير) أولاً قبل الإغلاق النهائي والترحيل.");

        session.ClosedByUserId = request.ClosedByUserId;
        session.Status = PosSessionStatus.HardClosed;
        session.UpdatedAt = DateTime.UtcNow;

        // تحديد التوجيهات المحاسبية ومركز التكلفة (من الفرع أو من نقطة البيع)
        var revenueAccountId = session.PosConfig.Branch?.RevenueAccountId 
            ?? session.PosConfig.RevenueAccountId 
            ?? throw new Exception("حساب إيرادات المبيعات غير معرف في الفرع أو إعدادات نقطة البيع.");

        var costOfGoodsAccountId = session.PosConfig.Branch?.CostOfGoodsAccountId 
            ?? session.PosConfig.CostOfGoodsAccountId 
            ?? throw new Exception("حساب تكلفة البضاعة المباعة غير معرف في الفرع أو إعدادات نقطة البيع.");

        var inventoryAccountId = session.PosConfig.Branch?.InventoryAccountId 
            ?? session.PosConfig.InventoryAccountId 
            ?? throw new Exception("حساب المخزون غير معرف في الفرع أو إعدادات نقطة البيع.");

        var discountAccountId = session.PosConfig.Branch?.DiscountAccountId 
            ?? session.PosConfig.DiscountAccountId 
            ?? throw new Exception("حساب الخصم غير معرف في الفرع أو إعدادات نقطة البيع.");

        var taxAccountId = session.PosConfig.Branch?.TaxAccountId 
            ?? session.PosConfig.TaxAccountId 
            ?? throw new Exception("حساب الضريبة غير معرف في الفرع أو إعدادات نقطة البيع.");

        var receivableAccountId = session.PosConfig.Branch?.CustomerReceivableAccountId 
            ?? session.PosConfig.CustomerReceivableAccountId 
            ?? throw new Exception("حساب ذمم العملاء غير معرف في الفرع أو إعدادات نقطة البيع.");

        var costCenterId = session.PosConfig.Branch?.CostCenterId 
            ?? session.PosConfig.CostCenterId;

        // ==========================================
        // 1. توليد القيد المحاسبي المجمع للوردية
        // ==========================================
        
        // جلب العملة الأساسية والفترة المالية المفتوحة
        var baseCurr = await _context.Currencies.FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken)
            ?? throw new Exception("العملة الأساسية غير معرفة.");
        var fiscalPeriod = await _context.FiscalPeriods.FirstOrDefaultAsync(p => !p.IsClosed, cancellationToken)
            ?? throw new Exception("لا توجد فترة مالية مفتوحة.");

        // حساب إجمالي المبيعات، المرتجعات، الضرائب، الخصومات
        var salesOrders = session.Orders.Where(o => o.Status == PosOrderStatus.Completed && (o.Type == PosOrderType.Sale || o.Type == PosOrderType.CreditSale)).ToList();
        var refundOrders = session.Orders.Where(o => o.Status == PosOrderStatus.Completed && o.Type == PosOrderType.Refund).ToList();

        var totalSalesSubTotal = salesOrders.Sum(o => o.SubTotal);
        var totalSalesTax = salesOrders.Sum(o => o.TaxAmount);
        var totalSalesDiscount = salesOrders.Sum(o => o.DiscountAmount);

        var totalRefundSubTotal = refundOrders.Sum(o => o.SubTotal);
        var totalRefundTax = refundOrders.Sum(o => o.TaxAmount);
        var totalRefundDiscount = refundOrders.Sum(o => o.DiscountAmount);

        // القيم الصافية للترحيل
        var netRevenue = totalSalesSubTotal - totalRefundSubTotal;
        var netTax = totalSalesTax - totalRefundTax;
        var netDiscount = totalSalesDiscount - totalRefundDiscount;

        // جلب جميع مدفوعات هذه الوردية من قاعدة البيانات
        var dbPayments = await _context.PosPayments
            .Include(p => p.Order)
            .Include(p => p.PaymentMethod).ThenInclude(pm => pm.Safe)
            .Include(p => p.PaymentMethod).ThenInclude(pm => pm.Bank)
            .Where(p => p.SessionId == session.Id)
            .ToListAsync(cancellationToken);

        // تجميع المدفوعات المستلمة بالوردية حسب الحساب المحاسبي للعمليات
        var allPayments = dbPayments
            .Where(p => p.PaymentMethod.Type != PaymentMethodType.Credit)
            .GroupBy(p => {
                // 1. التوجيه المالي بناءً على إعدادات طريقة الدفع بنقطة البيع الحالية
                var configMethod = session.PosConfig.PaymentMethods
                    .FirstOrDefault(pm => pm.PaymentMethodId == p.PaymentMethodId);
                
                if (configMethod != null && configMethod.BankId.HasValue && configMethod.Bank != null)
                {
                    return configMethod.Bank.AccountId;
                }

                // 2. كبديل احتياطي: استخدام حسابات طريقة الدفع العامة
                if (p.PaymentMethod.AccountId.HasValue) return p.PaymentMethod.AccountId.Value;
                if (p.PaymentMethod.Safe != null) return p.PaymentMethod.Safe.AccountId;
                if (p.PaymentMethod.Bank != null) return p.PaymentMethod.Bank.AccountId;
                if (session.PosConfig.Safe != null) return session.PosConfig.Safe.AccountId;
                return 0; // سنعالج الصفر كخطأ تهيئة
            })
            .Select(g => new
            {
                AccountId = g.Key,
                Amount = g.Sum(p => p.Type == PosPaymentType.Refund ? -p.Amount : p.Amount)
            })
            .Where(g => g.Amount != 0)
            .ToList();

        // التحقق من تهيئة الحسابات المحاسبية لطرق الدفع
        if (allPayments.Any(p => p.AccountId == 0))
        {
            throw new Exception("خطأ في التهيئة المحاسبية: يرجى ربط طرق الدفع المستخدمة (نقدي/بطاقة) بحساب محاسبي أو خزينة/بنك، أو تحديد خزينة افتراضية لنقطة البيع.");
        }

        // حساب إجمالي البيع الآجل (ذمم العملاء)
        // وهو عبارة عن المبالغ المتبقية غير المدفوعة للفواتير الآجلة ناقص المرتجعات الآجلة ناقص تحصيلات الديون بالوردية
        var totalCreditSaleAmount = salesOrders.Where(o => o.Type == PosOrderType.CreditSale).Sum(o => o.RemainingAmount);
        var totalCreditRefundAmount = refundOrders.Where(o => o.Type == PosOrderType.CreditSale).Sum(o => o.RemainingAmount); // إن وجد جزء آجل مرتجع
        var totalDebtCollectionAmount = dbPayments.Where(p => p.Type == PosPaymentType.DebtCollection).Sum(p => p.Amount);
        var netReceivables = totalCreditSaleAmount - totalCreditRefundAmount - totalDebtCollectionAmount;

        // حساب أرقام تسلسل القيود (البحث عن آخر قيد يبدأ بـ -JE لضمان تسلسل موحد لجميع القيود في النظام)
        var entries = await _context.JournalEntries
            .AsNoTracking()
            .Where(j => j.EntryNumber.StartsWith("JE-"))
            .Select(j => j.EntryNumber)
            .ToListAsync(cancellationToken);

        int maxNum = 0;
        foreach (var entryNum in entries)
        {
            var parts = entryNum.Split('-');
            if (parts.Length > 0 && int.TryParse(parts[^1], out int parsed))
            {
                if (parsed > maxNum) maxNum = parsed;
            }
        }
        int nextNum = maxNum + 1;

        var jeNumber = $"JE-{nextNum:D6}";
        var journalEntry = new JournalEntry
        {
            EntryNumber = jeNumber,
            EntryDate = DateTime.Today,
            Description = $"قيد مبيعات مجمع لنقاط البيع - الوردية {session.SessionNumber}",
            Reference = session.SessionNumber,
            Status = JournalEntryStatus.Posted, // ترحيل مباشر عند الإغلاق النهائي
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
                CostCenterId = session.PosConfig.CostCenterId,
                LineOrder = lineOrder++
            });
        }

        // 2. حساب ذمم العملاء لكل عميل بشكل منفصل لربط القيود الفرعية

        var creditSalesByCustomer = salesOrders
            .Where(o => o.Type == PosOrderType.CreditSale && o.CustomerId.HasValue)
            .GroupBy(o => o.CustomerId!.Value)
            .ToDictionary(g => g.Key, g => g.Sum(o => o.RemainingAmount));

        var creditRefundsByCustomer = refundOrders
            .Where(o => o.Type == PosOrderType.CreditSale && o.CustomerId.HasValue)
            .GroupBy(o => o.CustomerId!.Value)
            .ToDictionary(g => g.Key, g => g.Sum(o => o.RemainingAmount));

        var collectionsByCustomer = dbPayments
            .Where(p => p.Type == PosPaymentType.DebtCollection && p.Order != null && p.Order.CustomerId.HasValue)
            .GroupBy(p => p.Order.CustomerId!.Value)
            .ToDictionary(g => g.Key, g => g.Sum(p => p.Amount));

        // الحصول على قائمة بجميع العملاء المشاركين في العمليات الآجلة أو التحصيل بالوردية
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

                journalEntry.Lines.Add(new JournalEntryLine
                {
                    AccountId = receivableAccountId,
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

        // 3. حساب الخصومات الممنوحة (المدين بالخصم الصافي)
        if (netDiscount != 0)
        {
            journalEntry.Lines.Add(new JournalEntryLine
            {
                AccountId = discountAccountId,
                DebitAmount = netDiscount > 0 ? netDiscount : 0m,
                CreditAmount = netDiscount < 0 ? Math.Abs(netDiscount) : 0m,
                BaseDebitAmount = netDiscount > 0 ? netDiscount : 0m,
                BaseCreditAmount = netDiscount < 0 ? Math.Abs(netDiscount) : 0m,
                Description = $"صافي الخصومات الممنوحة الوردية {session.SessionNumber}",
                CostCenterId = costCenterId,
                LineOrder = lineOrder++
            });
        }

        // أسطر الدائن:
        // 4. حساب الإيرادات (المبيعات)
        if (netRevenue != 0)
        {
            journalEntry.Lines.Add(new JournalEntryLine
            {
                AccountId = revenueAccountId,
                DebitAmount = netRevenue < 0 ? Math.Abs(netRevenue) : 0m,
                CreditAmount = netRevenue > 0 ? netRevenue : 0m,
                BaseDebitAmount = netRevenue < 0 ? Math.Abs(netRevenue) : 0m,
                BaseCreditAmount = netRevenue > 0 ? netRevenue : 0m,
                Description = $"صافي إيرادات مبيعات الوردية {session.SessionNumber}",
                CostCenterId = costCenterId,
                LineOrder = lineOrder++
            });
        }

        // 5. حساب الضريبة
        if (netTax != 0)
        {
            journalEntry.Lines.Add(new JournalEntryLine
            {
                AccountId = taxAccountId,
                DebitAmount = netTax < 0 ? Math.Abs(netTax) : 0m,
                CreditAmount = netTax > 0 ? netTax : 0m,
                BaseDebitAmount = netTax < 0 ? Math.Abs(netTax) : 0m,
                BaseCreditAmount = netTax > 0 ? netTax : 0m,
                Description = $"صافي ضريبة مبيعات الوردية {session.SessionNumber}",
                CostCenterId = costCenterId,
                LineOrder = lineOrder++
            });
        }

        // موازنة القيد وتدقيقه
        var jeTotalDebit = journalEntry.Lines.Sum(l => l.DebitAmount);
        var jeTotalCredit = journalEntry.Lines.Sum(l => l.CreditAmount);

        if (Math.Round(jeTotalDebit, 2) != Math.Round(jeTotalCredit, 2))
        {
            // إذا وجد فرق طفيف جداً بسبب التقريب العشري، نقوم بتعديل طفيف على الإيرادات
            var diff = jeTotalDebit - jeTotalCredit;
            var revLine = journalEntry.Lines.FirstOrDefault(l => l.AccountId == revenueAccountId);
            if (revLine != null)
            {
                if (revLine.CreditAmount > 0) revLine.CreditAmount += diff;
                else revLine.DebitAmount -= diff;
                revLine.BaseCreditAmount = revLine.CreditAmount;
                revLine.BaseDebitAmount = revLine.DebitAmount;
            }
        }

        _context.JournalEntries.Add(journalEntry);
        await _context.SaveChangesAsync(cancellationToken);

        session.JournalEntryId = journalEntry.Id;

        // ==========================================
        // 2. توليد قيد التكلفة (COGS) المنفصل
        // ==========================================
        var salesCost = salesOrders.SelectMany(o => o.Lines).Sum(l => l.Quantity * l.UnitCost);
        var refundCost = refundOrders.SelectMany(o => o.Lines).Sum(l => l.Quantity * l.UnitCost);
        var netCOGS = salesCost - refundCost;

        if (netCOGS != 0)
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

            // مدين: حساب تكلفة البضاعة المباعة (COGS)
            cogsJournalEntry.Lines.Add(new JournalEntryLine
            {
                AccountId = costOfGoodsAccountId,
                DebitAmount = netCOGS > 0 ? netCOGS : 0m,
                CreditAmount = netCOGS < 0 ? Math.Abs(netCOGS) : 0m,
                BaseDebitAmount = netCOGS > 0 ? netCOGS : 0m,
                BaseCreditAmount = netCOGS < 0 ? Math.Abs(netCOGS) : 0m,
                Description = $"تكلفة مبيعات الوردية {session.SessionNumber}",
                CostCenterId = costCenterId,
                LineOrder = 1
            });

            // دائن: حساب المخزون
            cogsJournalEntry.Lines.Add(new JournalEntryLine
            {
                AccountId = inventoryAccountId,
                DebitAmount = netCOGS < 0 ? Math.Abs(netCOGS) : 0m,
                CreditAmount = netCOGS > 0 ? netCOGS : 0m,
                BaseDebitAmount = netCOGS < 0 ? Math.Abs(netCOGS) : 0m,
                BaseCreditAmount = netCOGS > 0 ? netCOGS : 0m,
                Description = $"مخزون مبيعات الوردية {session.SessionNumber}",
                CostCenterId = costCenterId,
                LineOrder = 2
            });

            _context.JournalEntries.Add(cogsJournalEntry);
            await _context.SaveChangesAsync(cancellationToken);
            session.CogsJournalEntryId = cogsJournalEntry.Id;
        }

        await _context.SaveChangesAsync(cancellationToken);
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
    public RevertHardCloseSessionCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(RevertHardCloseSessionCommand request, CancellationToken cancellationToken)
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
}
