using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Sales.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Sales.Queries;

// 1. Debt Aging Models & Query
public class DebtAgingDto
{
    public int CustomerId { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public decimal TotalDebt { get; set; }
    public decimal Age0To30 { get; set; }
    public decimal Age31To60 { get; set; }
    public decimal Age61To90 { get; set; }
    public decimal AgeAbove90 { get; set; }
    public string? GuarantorNames { get; set; }
}

public class GetDebtAgingQuery : IRequest<List<DebtAgingDto>>
{
    public int? BranchId { get; set; }
    public int? CustomerId { get; set; }
}

public class GetDebtAgingQueryHandler : IRequestHandler<GetDebtAgingQuery, List<DebtAgingDto>>
{
    private readonly IERPDbContext _context;
    public GetDebtAgingQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<DebtAgingDto>> Handle(GetDebtAgingQuery request, CancellationToken cancellationToken)
    {
        var query = _context.SalesInvoices
            .AsNoTracking()
            .Where(i => i.Status == SalesInvoiceStatus.Approved && i.RemainingAmount > 0);

        if (request.BranchId.HasValue)
        {
            query = query.Where(i => i.BranchId == request.BranchId.Value);
        }

        if (request.CustomerId.HasValue)
        {
            query = query.Where(i => i.CustomerId == request.CustomerId.Value);
        }

        var invoices = await query
            .Select(i => new
            {
                i.CustomerId,
                CustomerName = i.Customer.NameAr,
                i.RemainingAmount,
                i.InvoiceDate,
                GuarantorName = i.GuarantorEmployee != null
                    ? (i.GuarantorEmployee.FirstNameAr + " " + i.GuarantorEmployee.LastNameAr)
                    : null
            })
            .ToListAsync(cancellationToken);
        var today = DateTime.Today;

        var grouped = invoices
            .GroupBy(i => new { i.CustomerId, i.CustomerName })
            .Select(g =>
            {
                var result = new DebtAgingDto
                {
                    CustomerId = g.Key.CustomerId,
                    CustomerName = g.Key.CustomerName,
                    TotalDebt = g.Sum(i => i.RemainingAmount),
                    GuarantorNames = string.Join(", ", g.Where(i => i.GuarantorName != null).Select(i => i.GuarantorName!).Distinct())
                };

                foreach (var inv in g)
                {
                    var days = (today - inv.InvoiceDate).Days;
                    if (days <= 30)
                        result.Age0To30 += inv.RemainingAmount;
                    else if (days <= 60)
                        result.Age31To60 += inv.RemainingAmount;
                    else if (days <= 90)
                        result.Age61To90 += inv.RemainingAmount;
                    else
                        result.AgeAbove90 += inv.RemainingAmount;
                }

                return result;
            })
            .OrderByDescending(r => r.TotalDebt)
            .ToList();

        return grouped;
    }
}

// 2. Device Lifecycle Models & Query
public class DeviceLifecycleDto
{
    public string SerialNumber { get; set; } = string.Empty;
    public string ItemName { get; set; } = string.Empty;
    public string ItemCode { get; set; } = string.Empty;
    public List<DeviceLifecycleEventDto> Events { get; set; } = new();
}

public class DeviceLifecycleEventDto
{
    public DateTime EventDate { get; set; }
    public string EventType { get; set; } = string.Empty; // Purchase, Sale, Return, TradeIn, Service
    public string Description { get; set; } = string.Empty;
    public string ReferenceNumber { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;
    public string UserOrCustomer { get; set; } = string.Empty;
}

public class GetDeviceLifecycleQuery : IRequest<DeviceLifecycleDto?>
{
    public string SerialNumber { get; set; } = null!;
}

public class GetDeviceLifecycleQueryHandler : IRequestHandler<GetDeviceLifecycleQuery, DeviceLifecycleDto?>
{
    private readonly IERPDbContext _context;
    public GetDeviceLifecycleQueryHandler(IERPDbContext context) => _context = context;

    public async Task<DeviceLifecycleDto?> Handle(GetDeviceLifecycleQuery request, CancellationToken cancellationToken)
    {
        var serial = await _context.ItemSerials
            .AsNoTracking()
            .Include(s => s.Item)
            .FirstOrDefaultAsync(s => s.SerialNumber == request.SerialNumber, cancellationToken);

        if (serial == null) return null;

        var dto = new DeviceLifecycleDto
        {
            SerialNumber = serial.SerialNumber,
            ItemName = serial.Item.NameAr,
            ItemCode = serial.Item.ItemCode
        };

        // Trace purchases/receipts (via Inventory Movement)
        var movements = await _context.InventoryMovementLines
            .AsNoTracking()
            .Include(l => l.InventoryMovement)
            .ThenInclude(m => m.Warehouse)
            .Where(l => l.SerialLinks.Any(s => s.ItemSerialId == serial.Id))
            .ToListAsync(cancellationToken);

        foreach (var mov in movements)
        {
            dto.Events.Add(new DeviceLifecycleEventDto
            {
                EventDate = mov.InventoryMovement.MovementDate,
                EventType = mov.InventoryMovement.MovementType == Domain.Inventory.Enums.MovementType.GoodsReceipt ? "Purchase" : "Movement",
                Description = mov.InventoryMovement.Description ?? "حركة مخزنية للجهاز",
                ReferenceNumber = mov.InventoryMovement.MovementNumber,
                Location = mov.InventoryMovement.Warehouse.NameAr,
                UserOrCustomer = mov.InventoryMovement.ApprovedBy ?? "النظام"
            });
        }

        // Trace sales (via SalesInvoiceLine)
        var sales = await _context.SalesInvoiceLines
            .AsNoTracking()
            .Include(l => l.SalesInvoice)
            .ThenInclude(i => i.Customer)
            .Include(l => l.SalesInvoice)
            .ThenInclude(i => i.Branch)
            .Where(l => l.ItemSerialId == serial.Id && l.SalesInvoice.Status == SalesInvoiceStatus.Approved)
            .ToListAsync(cancellationToken);

        foreach (var s in sales)
        {
            dto.Events.Add(new DeviceLifecycleEventDto
            {
                EventDate = s.SalesInvoice.InvoiceDate,
                EventType = "Sale",
                Description = $"بيع جهاز للعميل بقيمة {s.UnitPrice:N2} د.أ",
                ReferenceNumber = s.SalesInvoice.InvoiceNumber,
                Location = s.SalesInvoice.Branch.NameAr,
                UserOrCustomer = s.SalesInvoice.Customer.NameAr
            });
        }

        // Trace trade-ins (via TradeInTransaction)
        var tradeins = await _context.TradeInTransactions
            .AsNoTracking()
            .Include(t => t.Customer)
            .Include(t => t.Branch)
            .Where(t => t.SerialNumber == request.SerialNumber)
            .ToListAsync(cancellationToken);

        foreach (var t in tradeins)
        {
            dto.Events.Add(new DeviceLifecycleEventDto
            {
                EventDate = t.TransactionDate,
                EventType = "TradeIn",
                Description = $"مقايضة وشراء جهاز مستعمل بقيمة {t.PurchasePrice:N2} د.أ - حالة الفحص ({t.DeviceCondition})",
                ReferenceNumber = t.TransactionNumber,
                Location = t.Branch.NameAr,
                UserOrCustomer = t.Customer.NameAr
            });
        }

        dto.Events = dto.Events.OrderBy(e => e.EventDate).ToList();
        return dto;
    }
}

// 3. Profitability Models & Query
public class ProfitabilityReportDto
{
    public int InvoiceId { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
    public DateTime InvoiceDate { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public string BranchName { get; set; } = string.Empty;
    public decimal TotalAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal CostAmount { get; set; }
    public decimal ProfitAmount { get; set; }
    public decimal MarginPercentage { get; set; }
}

public class GetProfitabilityQuery : IRequest<List<ProfitabilityReportDto>>
{
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public int? BranchId { get; set; }
}

public class GetProfitabilityQueryHandler : IRequestHandler<GetProfitabilityQuery, List<ProfitabilityReportDto>>
{
    private readonly IERPDbContext _context;
    public GetProfitabilityQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<ProfitabilityReportDto>> Handle(GetProfitabilityQuery request, CancellationToken cancellationToken)
    {
        var query = _context.SalesInvoices
            .AsNoTracking()
            .Where(i => i.Status == SalesInvoiceStatus.Approved);

        if (request.FromDate.HasValue)
        {
            query = query.Where(i => i.InvoiceDate >= request.FromDate.Value);
        }

        if (request.ToDate.HasValue)
        {
            query = query.Where(i => i.InvoiceDate <= request.ToDate.Value);
        }

        if (request.BranchId.HasValue)
        {
            query = query.Where(i => i.BranchId == request.BranchId.Value);
        }

        var invoices = await query
            .Select(i => new
            {
                i.Id,
                i.InvoiceNumber,
                i.InvoiceDate,
                CustomerName = i.Customer.NameAr,
                BranchName = i.Branch.NameAr,
                i.TotalAmount,
                i.TaxAmount,
                Cost = i.Lines.Sum(l => l.CostPrice * l.Quantity)
            })
            .ToListAsync(cancellationToken);

        var result = invoices.Select(i =>
        {
            var cost = i.Cost;
            var netSales = i.TotalAmount - i.TaxAmount;
            var profit = netSales - cost;
            var margin = netSales > 0 ? (profit / netSales) * 100 : 0m;

            return new ProfitabilityReportDto
            {
                InvoiceId = i.Id,
                InvoiceNumber = i.InvoiceNumber,
                InvoiceDate = i.InvoiceDate,
                CustomerName = i.CustomerName,
                BranchName = i.BranchName,
                TotalAmount = i.TotalAmount,
                TaxAmount = i.TaxAmount,
                CostAmount = cost,
                ProfitAmount = profit,
                MarginPercentage = margin
            };
        })
        .OrderByDescending(r => r.InvoiceDate)
        .ToList();

        return result;
    }
}
