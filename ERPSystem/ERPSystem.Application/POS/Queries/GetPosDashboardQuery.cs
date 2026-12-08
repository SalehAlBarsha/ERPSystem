using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.POS.DTOs;
using ERPSystem.Domain.POS.Entities;
using ERPSystem.Domain.POS.Enums;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.POS.Queries;

public class GetPosDashboardQuery : IRequest<PosDashboardDto>
{
    public DateTime? Date { get; set; }
}

public class GetPosDashboardQueryHandler : IRequestHandler<GetPosDashboardQuery, PosDashboardDto>
{
    private readonly IERPDbContext _context;

    public GetPosDashboardQueryHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<PosDashboardDto> Handle(GetPosDashboardQuery request, CancellationToken cancellationToken)
    {
        var targetDate = request.Date?.Date ?? DateTime.UtcNow.Date;
        var nextDate = targetDate.AddDays(1);

        // 1. جلب فواتير اليوم المكتملة
        var todayOrders = await _context.PosOrders
            .AsNoTracking()
            .Include(o => o.Session)
                .ThenInclude(s => s.OpenedByUser)
            .Include(o => o.Session)
                .ThenInclude(s => s.PosConfig)
                    .ThenInclude(c => c.Branch)
            .Include(o => o.Session)
                .ThenInclude(s => s.PosConfig)
                    .ThenInclude(c => c.DefaultWarehouse)
            .Include(o => o.Customer)
            .Include(o => o.Payments)
                .ThenInclude(p => p.PaymentMethod)
            .Where(o => o.OrderDate >= targetDate && o.OrderDate < nextDate && o.Status == PosOrderStatus.Completed)
            .ToListAsync(cancellationToken);

        // حساب إجمالي المبيعات والمرتجعات اليوم
        var salesAmount = todayOrders
            .Where(o => o.Type == PosOrderType.Sale || o.Type == PosOrderType.CreditSale)
            .Sum(o => o.TotalAmount);

        var refundsAmount = todayOrders
            .Where(o => o.Type == PosOrderType.Refund)
            .Sum(o => o.TotalAmount);

        var totalSalesToday = salesAmount - refundsAmount;
        var totalOrdersTodayCount = todayOrders.Count;

        // 2. جلب الورديات النشطة (التي ليست مغلقة نهائياً)
        var activeSessions = await _context.PosSessions
            .AsNoTracking()
            .Include(s => s.PosConfig)
            .Include(s => s.OpenedByUser)
            .Include(s => s.ClosedByUser)
            .Include(s => s.JournalEntry)
            .Include(s => s.CogsJournalEntry)
            .Where(s => s.Status != PosSessionStatus.HardClosed)
            .ToListAsync(cancellationToken);

        var activeSessionsCount = activeSessions.Count;

        // 3. حساب النقدية المتوقعة بصناديق الورديات النشطة
        var activeSessionIds = activeSessions.Select(s => s.Id).ToList();

        var activePayments = await _context.PosPayments
            .AsNoTracking()
            .Include(p => p.PaymentMethod)
            .Where(p => p.SessionId.HasValue && activeSessionIds.Contains(p.SessionId.Value))
            .ToListAsync(cancellationToken);

        var activeCashMovements = await _context.PosCashMovements
            .AsNoTracking()
            .Where(m => activeSessionIds.Contains(m.SessionId))
            .ToListAsync(cancellationToken);

        decimal cashInDrawersTotal = 0m;
        var activeSessionDtos = new List<PosSessionDto>();

        foreach (var session in activeSessions)
        {
            var sPayments = activePayments.Where(p => p.SessionId == session.Id).ToList();
            var sMovements = activeCashMovements.Where(m => m.SessionId == session.Id).ToList();

            var cashSales = sPayments.Where(p => p.Type == PosPaymentType.Payment && p.PaymentMethod?.Type == PaymentMethodType.Cash).Sum(p => p.Amount);
            var cashRefunds = sPayments.Where(p => p.Type == PosPaymentType.Refund && p.PaymentMethod?.Type == PaymentMethodType.Cash).Sum(p => p.Amount);
            var cashDebt = sPayments.Where(p => p.Type == PosPaymentType.DebtCollection && p.PaymentMethod?.Type == PaymentMethodType.Cash).Sum(p => p.Amount);
            var cashIn = sMovements.Where(m => m.Type == PosCashMovementType.CashIn).Sum(m => m.Amount);
            var cashOut = sMovements.Where(m => m.Type == PosCashMovementType.CashOut || m.Type == PosCashMovementType.PettyCash).Sum(m => m.Amount);
            var cashDrop = sMovements.Where(m => m.Type == PosCashMovementType.CashDrop).Sum(m => m.Amount);

            var expectedCash = session.OpeningBalance + cashSales - cashRefunds + cashDebt + cashIn - cashOut - cashDrop;

            // نجمع النقدية المتوقعة للورديات النشطة فقط (المفتوحة والمغلقة مؤقتاً)
            cashInDrawersTotal += expectedCash;

            activeSessionDtos.Add(new PosSessionDto
            {
                Id = session.Id,
                SessionNumber = session.SessionNumber,
                PosConfigId = session.PosConfigId,
                PosConfigName = session.PosConfig.NameAr,
                OpenedByUserId = session.OpenedByUserId,
                OpenedByUserName = session.OpenedByUser?.FullNameAr ?? session.OpenedByUser?.Username ?? string.Empty,
                ClosedByUserId = session.ClosedByUserId,
                ClosedByUserName = session.ClosedByUser?.FullNameAr ?? session.ClosedByUser?.Username,
                OpenedAt = session.OpenedAt,
                ClosedAt = session.ClosedAt,
                OpeningBalance = session.OpeningBalance,
                ClosingBalance = session.ClosingBalance,
                ExpectedBalance = expectedCash,
                Difference = session.Difference ?? (session.ClosingBalance.HasValue ? session.ClosingBalance.Value - expectedCash : 0m),
                DifferenceNotes = session.DifferenceNotes,
                Status = session.Status,
                IsSynced = session.IsSynced,
                SyncedAt = session.SyncedAt,
                JournalEntryId = session.JournalEntryId,
                JournalEntryNumber = session.JournalEntry?.EntryNumber,
                CogsJournalEntryId = session.CogsJournalEntryId,
                CogsJournalEntryNumber = session.CogsJournalEntry?.EntryNumber
            });
        }

        // 4. تجميع المبيعات لكل فرع/نقطة بيع
        var configs = await _context.PosConfigs.AsNoTracking().ToListAsync(cancellationToken);
        var salesByTerminal = configs.Select(c =>
        {
            var terminalOrders = todayOrders.Where(o => o.Session?.PosConfigId == c.Id).ToList();
            var tSales = terminalOrders.Where(o => o.Type == PosOrderType.Sale || o.Type == PosOrderType.CreditSale).Sum(o => o.TotalAmount);
            var tRefunds = terminalOrders.Where(o => o.Type == PosOrderType.Refund).Sum(o => o.TotalAmount);
            return new SalesByTerminalDto
            {
                TerminalName = c.NameAr,
                TerminalCode = c.Code,
                TotalSales = tSales - tRefunds,
                OrdersCount = terminalOrders.Count
            };
        }).ToList();

        // 5. تجميع المبيعات حسب وسيلة الدفع اليوم
        var todayPayments = todayOrders.SelectMany(o => o.Payments).ToList();
        var salesByPaymentMethod = todayPayments
            .GroupBy(p => new { 
                NameAr = p.PaymentMethod?.NameAr ?? "أخرى", 
                Code = p.PaymentMethod?.Code ?? "OTHER" 
            })
            .Select(g => new SalesByPaymentMethodDto
            {
                PaymentMethodName = g.Key.NameAr,
                PaymentMethodCode = g.Key.Code,
                TotalAmount = g.Sum(p => p.Type == PosPaymentType.Refund ? -p.Amount : p.Amount)
            }).ToList();

        // حساب المبالغ الآجلة غير المسددة اليوم وإضافتها للمخطط
        var creditSalesRemaining = todayOrders
            .Where(o => o.Type == PosOrderType.CreditSale)
            .Sum(o => o.RemainingAmount);

        if (creditSalesRemaining > 0)
        {
            var existingCredit = salesByPaymentMethod.FirstOrDefault(pm => pm.PaymentMethodCode == "CREDIT");
            if (existingCredit != null)
            {
                existingCredit.TotalAmount += creditSalesRemaining;
            }
            else
            {
                salesByPaymentMethod.Add(new SalesByPaymentMethodDto
                {
                    PaymentMethodName = "آجل (ذمم)",
                    PaymentMethodCode = "CREDIT",
                    TotalAmount = creditSalesRemaining
                });
            }
        }

        // 6. المنتجات الأكثر مبيعاً اليوم
        var todayLines = await _context.PosOrderLines
            .AsNoTracking()
            .Include(l => l.Item)
            .Include(l => l.Order)
            .Where(l => l.Order.OrderDate >= targetDate && l.Order.OrderDate < nextDate && l.Order.Status == PosOrderStatus.Completed)
            .ToListAsync(cancellationToken);

        var topSellingProducts = todayLines
            .GroupBy(l => new { l.ItemId, l.Item.NameAr, l.Item.ItemCode })
            .Select(g => new SalesByProductDto
            {
                ProductName = g.Key.NameAr,
                ProductCode = g.Key.ItemCode,
                TotalQuantity = g.Sum(l => l.Order.Type == PosOrderType.Refund ? -l.Quantity : l.Quantity),
                TotalSales = g.Sum(l => l.Order.Type == PosOrderType.Refund ? -l.LineTotal : l.LineTotal)
            })
            .OrderByDescending(p => p.TotalSales)
            .Take(5)
            .ToList();

        // 7. آخر 10 فواتير مسجلة اليوم
        var recentOrders = todayOrders
            .OrderByDescending(o => o.OrderDate)
            .Take(10)
            .Select(PosOrderMapper.MapToDto)
            .ToList();

        return new PosDashboardDto
        {
            TotalSalesToday = totalSalesToday,
            TotalOrdersTodayCount = totalOrdersTodayCount,
            ActiveSessionsCount = activeSessionsCount,
            CashInDrawersTotal = cashInDrawersTotal,
            ActiveSessions = activeSessionDtos,
            RecentOrders = recentOrders,
            SalesByTerminal = salesByTerminal,
            SalesByPaymentMethod = salesByPaymentMethod,
            TopSellingProducts = topSellingProducts
        };
    }
}
