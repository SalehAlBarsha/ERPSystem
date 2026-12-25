using ERPSystem.Application.Accounting.JournalEntries.DTOs;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.Common.Models;
using ERPSystem.Domain.Accounting.Enums;
using ERPSystem.Domain.Sales.Entities;
using ERPSystem.Domain.HR.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.JournalEntries.Queries;

public class GetJournalEntriesQuery : IRequest<List<JournalEntryDto>>
{
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public JournalEntryStatus? Status { get; set; }
    public bool? IsDistributed { get; set; }
    public string? CurrentUserId { get; set; }
}

public class GetJournalEntriesQueryHandler : IRequestHandler<GetJournalEntriesQuery, List<JournalEntryDto>>
{
    private readonly IERPDbContext _context;

    public GetJournalEntriesQueryHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<List<JournalEntryDto>> Handle(GetJournalEntriesQuery request, CancellationToken cancellationToken)
    {
        var query = _context.JournalEntries
            .AsNoTracking()
            .Include(j => j.Currency)
            .Include(j => j.Lines)
                .ThenInclude(l => l.Account)
            .Include(j => j.Lines)
                .ThenInclude(l => l.CostCenter)
            .Include(j => j.Lines)
                .ThenInclude(l => l.Customer)
            .Include(j => j.Lines)
                .ThenInclude(l => l.Vendor)
            .AsQueryable();

        // Date filters
        if (request.FromDate.HasValue)
            query = query.Where(j => j.EntryDate >= request.FromDate.Value.Date);
        if (request.ToDate.HasValue)
            query = query.Where(j => j.EntryDate < request.ToDate.Value.Date.AddDays(1));

        // Status filter
        if (request.Status.HasValue)
            query = query.Where(j => j.Status == request.Status.Value);

        if (request.IsDistributed.HasValue)
            query = query.Where(j => j.Lines.Any(l => l.CostCenterId.HasValue) == request.IsDistributed.Value);

        if (!string.IsNullOrEmpty(request.CurrentUserId))
        {
            query = query.Where(j => j.Lines.All(l => _context.UserAccounts.Any(ua => ua.AccountId == l.AccountId && ua.UserId == request.CurrentUserId)));
        }

        var entries = await query
            .OrderByDescending(j => j.EntryDate)
            .ThenByDescending(j => j.EntryNumber)
            .ToListAsync(cancellationToken);

        var entryIds = entries.Select(e => e.Id).ToList();
        var linkedVouchers = await _context.Vouchers
            .AsNoTracking()
            .Where(v => v.JournalEntryId.HasValue && entryIds.Contains(v.JournalEntryId.Value))
            .ToListAsync(cancellationToken);

        var linkedPosSessions = await _context.PosSessions
            .AsNoTracking()
            .Where(s => (s.JournalEntryId.HasValue && entryIds.Contains(s.JournalEntryId.Value)) || (s.CogsJournalEntryId.HasValue && entryIds.Contains(s.CogsJournalEntryId.Value)))
            .ToListAsync(cancellationToken);

        var linkedMovements = await _context.InventoryMovements
            .AsNoTracking()
            .Where(m => m.JournalEntryId.HasValue && entryIds.Contains(m.JournalEntryId.Value))
            .ToListAsync(cancellationToken);

        var linkedSalesInvoices = await _context.SalesInvoices
            .AsNoTracking()
            .Where(i => i.JournalEntryId.HasValue && entryIds.Contains(i.JournalEntryId.Value))
            .ToListAsync(cancellationToken);

        var linkedPayrolls = await _context.Payrolls
            .AsNoTracking()
            .Where(p => p.JournalEntryId.HasValue && entryIds.Contains(p.JournalEntryId.Value))
            .ToListAsync(cancellationToken);

        var linkedClearings = await _context.ClearingTransactions
            .AsNoTracking()
            .Where(c => c.JournalEntryId.HasValue && entryIds.Contains(c.JournalEntryId.Value))
            .ToListAsync(cancellationToken);

        var linkedTradeIns = await _context.TradeInTransactions
            .AsNoTracking()
            .Where(t => t.JournalEntryId.HasValue && entryIds.Contains(t.JournalEntryId.Value))
            .ToListAsync(cancellationToken);

        var result = entries.Select(e =>
        {
            var voucher = linkedVouchers.FirstOrDefault(v => v.JournalEntryId == e.Id);
            var posSession = linkedPosSessions.FirstOrDefault(s => s.JournalEntryId == e.Id || s.CogsJournalEntryId == e.Id);
            var movement = linkedMovements.FirstOrDefault(m => m.JournalEntryId == e.Id);
            var salesInvoice = linkedSalesInvoices.FirstOrDefault(i => i.JournalEntryId == e.Id);
            var payroll = linkedPayrolls.FirstOrDefault(p => p.JournalEntryId == e.Id);
            var clearing = linkedClearings.FirstOrDefault(c => c.JournalEntryId == e.Id);
            var tradeIn = linkedTradeIns.FirstOrDefault(t => t.JournalEntryId == e.Id);

            bool hasDependent = voucher != null || posSession != null || movement != null || salesInvoice != null || payroll != null || clearing != null || tradeIn != null;
            string? depDescription = null;

            if (voucher != null)
            {
                depDescription = $"سند {(voucher.VoucherType == Domain.Accounting.Enums.VoucherType.Receipt ? "قبض" : "صرف")} رقم {voucher.VoucherNumber}";
            }
            else if (posSession != null)
            {
                var isCogs = posSession.CogsJournalEntryId == e.Id;
                depDescription = $"وردية نقاط بيع رقم {posSession.SessionNumber} (قيد {(isCogs ? "التكلفة" : "المبيعات")})";
            }
            else if (movement != null)
            {
                string typeAr = movement.MovementType switch
                {
                    Domain.Inventory.Enums.MovementType.GoodsReceipt => "إذن استلام مخزني",
                    Domain.Inventory.Enums.MovementType.StockAddition => "إذن إضافة مخزني",
                    Domain.Inventory.Enums.MovementType.GoodsIssue => "إذن صرف مخزني",
                    Domain.Inventory.Enums.MovementType.StockTransfer => "تحويل مخزني",
                    Domain.Inventory.Enums.MovementType.ShortageAdjustment => "تسوية عجز مخزني",
                    Domain.Inventory.Enums.MovementType.OverageAdjustment => "تسوية فائض مخزني",
                    Domain.Inventory.Enums.MovementType.PurchaseReturn => "مرتجع مشتريات",
                    Domain.Inventory.Enums.MovementType.SalesReturn => "مرتجع مبيعات",
                    Domain.Inventory.Enums.MovementType.OpeningBalance => "رصيد افتتاحي",
                    _ => "حركة مخزنية"
                };
                depDescription = $"{typeAr} رقم {movement.MovementNumber}";
            }
            else if (salesInvoice != null)
            {
                depDescription = $"فاتورة مبيعات رقم {salesInvoice.InvoiceNumber}";
            }
            else if (payroll != null)
            {
                depDescription = $"مسير رواتب شهر {payroll.PeriodName}";
            }
            else if (clearing != null)
            {
                depDescription = $"تسوية مقاصة رقم {clearing.ClearingNumber}";
            }
            else if (tradeIn != null)
            {
                depDescription = $"عملية مقايضة رقم {tradeIn.TransactionNumber}";
            }

            return new JournalEntryDto
            {
                Id = e.Id,
                EntryNumber = e.EntryNumber,
                EntryDate = e.EntryDate,
                Description = e.Description,
                Reference = e.Reference,
                Status = e.Status,
                TotalDebit = e.Lines.Sum(l => l.DebitAmount),
                TotalCredit = e.Lines.Sum(l => l.CreditAmount),
                IsDistributed = e.Lines.Any(l => l.CostCenterId.HasValue),
                HasDependentTransactions = hasDependent,
                DependentTransactionDescription = depDescription,
                CurrencyId = e.CurrencyId,
                CurrencyName = e.Currency?.Code ?? "",
                ExchangeRate = e.ExchangeRate,
                ReversedFromEntryId = e.ReversedFromEntryId,
                IsReversal = e.IsReversal,
                Lines = e.Lines.OrderBy(l => l.LineOrder).Select(l => new JournalEntryLineDto
                {
                    Id = l.Id,
                    AccountId = l.AccountId,
                    AccountCode = l.Account?.AccountCode ?? "",
                    AccountNameAr = l.Account?.AccountNameAr ?? "",
                    DebitAmount = l.DebitAmount,
                    CreditAmount = l.CreditAmount,
                    Description = l.Description,
                    LineOrder = l.LineOrder,
                    CostCenterId = l.CostCenterId,
                    CostCenterName = l.CostCenter?.NameAr,
                    CustomerId = l.CustomerId,
                    CustomerName = l.Customer?.NameAr,
                    VendorId = l.VendorId,
                    VendorName = l.Vendor?.NameAr
                }).ToList()
            };
        }).ToList();

        // Filter by distribution status
        if (request.IsDistributed.HasValue)
            result = result.Where(e => e.IsDistributed == request.IsDistributed.Value).ToList();

        return result;
    }
}

public class GetJournalEntryByIdQuery : IRequest<JournalEntryDto?>
{
    public int Id { get; set; }
    public string? CurrentUserId { get; set; }
}

public class GetJournalEntryByIdQueryHandler : IRequestHandler<GetJournalEntryByIdQuery, JournalEntryDto?>
{
    private readonly IERPDbContext _context;
    public GetJournalEntryByIdQueryHandler(IERPDbContext context) => _context = context;

    public async Task<JournalEntryDto?> Handle(GetJournalEntryByIdQuery request, CancellationToken cancellationToken)
    {
        var e = await _context.JournalEntries
            .AsNoTracking()
            .Include(j => j.Currency)
            .Include(j => j.Lines).ThenInclude(l => l.Account)
            .Include(j => j.Lines).ThenInclude(l => l.CostCenter)
            .Include(j => j.Lines).ThenInclude(l => l.Customer)
            .Include(j => j.Lines).ThenInclude(l => l.Vendor)
            .FirstOrDefaultAsync(j => j.Id == request.Id, cancellationToken);

        if (e == null) return null;

        if (!string.IsNullOrEmpty(request.CurrentUserId))
        {
            var lineAccountIds = e.Lines.Select(l => l.AccountId).Distinct().ToList();
            var allowedCount = await _context.UserAccounts
                .AsNoTracking()
                .CountAsync(ua => ua.UserId == request.CurrentUserId && lineAccountIds.Contains(ua.AccountId), cancellationToken);
            if (allowedCount != lineAccountIds.Count)
                throw new UnauthorizedAccessException("ليس لديك صلاحية للاطلاع على أحد حسابات هذا القيد.");
        }

        var voucher = await _context.Vouchers
            .AsNoTracking()
            .FirstOrDefaultAsync(v => v.JournalEntryId == e.Id, cancellationToken);

        var posSession = await _context.PosSessions
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.JournalEntryId == e.Id || s.CogsJournalEntryId == e.Id, cancellationToken);

        var movement = await _context.InventoryMovements
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.JournalEntryId == e.Id, cancellationToken);

        var salesInvoice = await _context.SalesInvoices
            .AsNoTracking()
            .FirstOrDefaultAsync(i => i.JournalEntryId == e.Id, cancellationToken);

        var payroll = await _context.Payrolls
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.JournalEntryId == e.Id, cancellationToken);

        var clearing = await _context.ClearingTransactions
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.JournalEntryId == e.Id, cancellationToken);

        var tradeIn = await _context.TradeInTransactions
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.JournalEntryId == e.Id, cancellationToken);

        bool hasDependent = voucher != null || posSession != null || movement != null || salesInvoice != null || payroll != null || clearing != null || tradeIn != null;
        string? depDescription = null;

        if (voucher != null)
        {
            depDescription = $"سند {(voucher.VoucherType == Domain.Accounting.Enums.VoucherType.Receipt ? "قبض" : "صرف")} رقم {voucher.VoucherNumber}";
        }
        else if (posSession != null)
        {
            var isCogs = posSession.CogsJournalEntryId == e.Id;
            depDescription = $"وردية نقاط بيع رقم {posSession.SessionNumber} (قيد {(isCogs ? "التكلفة" : "المبيعات")})";
        }
        else if (movement != null)
        {
            string typeAr = movement.MovementType switch
            {
                Domain.Inventory.Enums.MovementType.GoodsReceipt => "إذن استلام مخزني",
                Domain.Inventory.Enums.MovementType.StockAddition => "إذن إضافة مخزني",
                Domain.Inventory.Enums.MovementType.GoodsIssue => "إذن صرف مخزني",
                Domain.Inventory.Enums.MovementType.StockTransfer => "تحويل مخزني",
                Domain.Inventory.Enums.MovementType.ShortageAdjustment => "تسوية عجز مخزني",
                Domain.Inventory.Enums.MovementType.OverageAdjustment => "تسوية فائض مخزني",
                Domain.Inventory.Enums.MovementType.PurchaseReturn => "مرتجع مشتريات",
                Domain.Inventory.Enums.MovementType.SalesReturn => "مرتجع مبيعات",
                Domain.Inventory.Enums.MovementType.OpeningBalance => "رصيد افتتاحي",
                _ => "حركة مخزنية"
            };
            depDescription = $"{typeAr} رقم {movement.MovementNumber}";
        }
        else if (salesInvoice != null)
        {
            depDescription = $"فاتورة مبيعات رقم {salesInvoice.InvoiceNumber}";
        }
        else if (payroll != null)
        {
            depDescription = $"مسير رواتب شهر {payroll.PeriodName}";
        }
        else if (clearing != null)
        {
            depDescription = $"تسوية مقاصة رقم {clearing.ClearingNumber}";
        }
        else if (tradeIn != null)
        {
            depDescription = $"عملية مقايضة رقم {tradeIn.TransactionNumber}";
        }

        return new JournalEntryDto
        {
            Id = e.Id,
            EntryNumber = e.EntryNumber,
            EntryDate = e.EntryDate,
            Description = e.Description,
            Reference = e.Reference,
            Status = e.Status,
            TotalDebit = e.Lines.Sum(l => l.DebitAmount),
            TotalCredit = e.Lines.Sum(l => l.CreditAmount),
            IsDistributed = e.Lines.Any(l => l.CostCenterId.HasValue),
            HasDependentTransactions = hasDependent,
            DependentTransactionDescription = depDescription,
            CurrencyId = e.CurrencyId,
            CurrencyName = e.Currency?.Code ?? "",
            ExchangeRate = e.ExchangeRate,
            ReversedFromEntryId = e.ReversedFromEntryId,
            IsReversal = e.IsReversal,
            Lines = e.Lines.OrderBy(l => l.LineOrder).Select(l => new JournalEntryLineDto
            {
                Id = l.Id,
                AccountId = l.AccountId,
                AccountCode = l.Account?.AccountCode ?? "",
                AccountNameAr = l.Account?.AccountNameAr ?? "",
                DebitAmount = l.DebitAmount,
                CreditAmount = l.CreditAmount,
                Description = l.Description,
                LineOrder = l.LineOrder,
                CostCenterId = l.CostCenterId,
                CostCenterName = l.CostCenter?.NameAr,
                CustomerId = l.CustomerId,
                CustomerName = l.Customer?.NameAr,
                VendorId = l.VendorId,
                VendorName = l.Vendor?.NameAr
            }).ToList()
        };
    }
}

public class GetJournalEntriesPagedQuery : IRequest<PagedResult<JournalEntryDto>>
{
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public JournalEntryStatus? Status { get; set; }
    public bool? IsDistributed { get; set; }
    public string? Search { get; set; }
    public int PageNumber { get; set; } = 0;
    public int PageSize { get; set; } = 10;
    public string? SortLabel { get; set; }
    public string? SortDirection { get; set; }
    public string? CurrentUserId { get; set; }
}

public class GetJournalEntriesPagedQueryHandler : IRequestHandler<GetJournalEntriesPagedQuery, PagedResult<JournalEntryDto>>
{
    private readonly IERPDbContext _context;
    public GetJournalEntriesPagedQueryHandler(IERPDbContext context) => _context = context;

    public async Task<PagedResult<JournalEntryDto>> Handle(GetJournalEntriesPagedQuery request, CancellationToken cancellationToken)
    {
        var query = _context.JournalEntries
            .AsNoTracking()
            .AsQueryable();

        // Date filters (inclusive ToDate)
        if (request.FromDate.HasValue)
            query = query.Where(j => j.EntryDate >= request.FromDate.Value.Date);
        if (request.ToDate.HasValue)
            query = query.Where(j => j.EntryDate < request.ToDate.Value.Date.AddDays(1));

        // Status filter
        if (request.Status.HasValue)
            query = query.Where(j => j.Status == request.Status.Value);

        // Distribution filter BEFORE Count and Skip/Take
        if (request.IsDistributed.HasValue)
            query = query.Where(j => j.Lines.Any(l => l.CostCenterId.HasValue) == request.IsDistributed.Value);

        // RLS filter
        if (!string.IsNullOrEmpty(request.CurrentUserId))
        {
            query = query.Where(j => j.Lines.All(l => _context.UserAccounts.Any(ua => ua.AccountId == l.AccountId && ua.UserId == request.CurrentUserId)));
        }

        // Search filter (EntryNumber, Description, Reference)
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            query = query.Where(j => j.EntryNumber.Contains(request.Search)
                || (j.Description != null && j.Description.Contains(request.Search))
                || (j.Reference != null && j.Reference.Contains(request.Search)));
        }

        var totalItems = await query.CountAsync(cancellationToken);
        if (totalItems == 0)
            return new PagedResult<JournalEntryDto>(new List<JournalEntryDto>(), 0, request.PageNumber, request.PageSize);

        // Sorting
        if (!string.IsNullOrWhiteSpace(request.SortLabel))
        {
            query = request.SortLabel switch
            {
                "EntryNumber" => request.SortDirection == "Descending" ? query.OrderByDescending(j => j.EntryNumber) : query.OrderBy(j => j.EntryNumber),
                "EntryDate" => request.SortDirection == "Descending" ? query.OrderByDescending(j => j.EntryDate) : query.OrderBy(j => j.EntryDate),
                "Status" => request.SortDirection == "Descending" ? query.OrderByDescending(j => j.Status) : query.OrderBy(j => j.Status),
                _ => request.SortDirection == "Descending" ? query.OrderByDescending(j => j.EntryDate) : query.OrderBy(j => j.EntryDate)
            };
        }
        else
        {
            query = query.OrderByDescending(j => j.EntryDate).ThenByDescending(j => j.EntryNumber);
        }

        var itemsQuery = query;
        if (request.PageSize > 0)
        {
            itemsQuery = itemsQuery.Skip(request.PageNumber * request.PageSize).Take(request.PageSize);
        }

        // SQL-side projection: avoids loading all JournalEntryLines + Accounts into memory for grid display
        var entries = await itemsQuery
            .Select(e => new JournalEntryDto
            {
                Id = e.Id,
                EntryNumber = e.EntryNumber,
                EntryDate = e.EntryDate,
                Description = e.Description,
                Reference = e.Reference,
                Status = e.Status,
                TotalDebit = e.Lines.Sum(l => l.DebitAmount),
                TotalCredit = e.Lines.Sum(l => l.CreditAmount),
                IsDistributed = e.Lines.Any(l => l.CostCenterId.HasValue),
                CurrencyId = e.CurrencyId,
                CurrencyName = e.Currency != null ? e.Currency.Code : "",
                ExchangeRate = e.ExchangeRate,
                ReversedFromEntryId = e.ReversedFromEntryId,
                IsReversal = e.IsReversal
            })
            .ToListAsync(cancellationToken);

        var entryIds = entries.Select(e => e.Id).ToList();
        if (entryIds.Count > 0)
        {
            var depMap = new Dictionary<int, string>();

            var vouchers = await _context.Vouchers
                .AsNoTracking()
                .Where(v => v.JournalEntryId.HasValue && entryIds.Contains(v.JournalEntryId.Value))
                .Select(v => new { JournalEntryId = v.JournalEntryId!.Value, v.VoucherType, v.VoucherNumber })
                .ToListAsync(cancellationToken);
            foreach (var v in vouchers)
                depMap.TryAdd(v.JournalEntryId, $"سند {(v.VoucherType == Domain.Accounting.Enums.VoucherType.Receipt ? "قبض" : "صرف")} رقم {v.VoucherNumber}");

            var posSessions = await _context.PosSessions
                .AsNoTracking()
                .Where(s => (s.JournalEntryId.HasValue && entryIds.Contains(s.JournalEntryId.Value)) || (s.CogsJournalEntryId.HasValue && entryIds.Contains(s.CogsJournalEntryId.Value)))
                .Select(s => new { s.JournalEntryId, s.CogsJournalEntryId, s.SessionNumber })
                .ToListAsync(cancellationToken);
            foreach (var s in posSessions)
            {
                if (s.JournalEntryId.HasValue)
                    depMap.TryAdd(s.JournalEntryId.Value, $"وردية نقاط بيع رقم {s.SessionNumber} (قيد المبيعات)");
                if (s.CogsJournalEntryId.HasValue)
                    depMap.TryAdd(s.CogsJournalEntryId.Value, $"وردية نقاط بيع رقم {s.SessionNumber} (قيد التكلفة)");
            }

            var movements = await _context.InventoryMovements
                .AsNoTracking()
                .Where(m => m.JournalEntryId.HasValue && entryIds.Contains(m.JournalEntryId.Value))
                .Select(m => new { JournalEntryId = m.JournalEntryId!.Value, m.MovementType, m.MovementNumber })
                .ToListAsync(cancellationToken);
            foreach (var m in movements)
            {
                string typeAr = m.MovementType switch
                {
                    Domain.Inventory.Enums.MovementType.GoodsReceipt => "إذن استلام مخزني",
                    Domain.Inventory.Enums.MovementType.StockAddition => "إذن إضافة مخزني",
                    Domain.Inventory.Enums.MovementType.GoodsIssue => "إذن صرف مخزني",
                    Domain.Inventory.Enums.MovementType.StockTransfer => "تحويل مخزني",
                    Domain.Inventory.Enums.MovementType.ShortageAdjustment => "تسوية عجز مخزني",
                    Domain.Inventory.Enums.MovementType.OverageAdjustment => "تسوية فائض مخزني",
                    Domain.Inventory.Enums.MovementType.PurchaseReturn => "مرتجع مشتريات",
                    Domain.Inventory.Enums.MovementType.SalesReturn => "مرتجع مبيعات",
                    Domain.Inventory.Enums.MovementType.OpeningBalance => "رصيد افتتاحي",
                    _ => "حركة مخزنية"
                };
                depMap.TryAdd(m.JournalEntryId, $"{typeAr} رقم {m.MovementNumber}");
            }

            var salesInvoices = await _context.SalesInvoices
                .AsNoTracking()
                .Where(i => i.JournalEntryId.HasValue && entryIds.Contains(i.JournalEntryId.Value))
                .Select(i => new { JournalEntryId = i.JournalEntryId!.Value, i.InvoiceNumber })
                .ToListAsync(cancellationToken);
            foreach (var i in salesInvoices)
                depMap.TryAdd(i.JournalEntryId, $"فاتورة مبيعات رقم {i.InvoiceNumber}");

            var payrolls = await _context.Payrolls
                .AsNoTracking()
                .Where(p => p.JournalEntryId.HasValue && entryIds.Contains(p.JournalEntryId.Value))
                .Select(p => new { JournalEntryId = p.JournalEntryId!.Value, p.PeriodName })
                .ToListAsync(cancellationToken);
            foreach (var p in payrolls)
                depMap.TryAdd(p.JournalEntryId, $"مسير رواتب شهر {p.PeriodName}");

            var clearings = await _context.ClearingTransactions
                .AsNoTracking()
                .Where(c => c.JournalEntryId.HasValue && entryIds.Contains(c.JournalEntryId.Value))
                .Select(c => new { JournalEntryId = c.JournalEntryId!.Value, c.ClearingNumber })
                .ToListAsync(cancellationToken);
            foreach (var c in clearings)
                depMap.TryAdd(c.JournalEntryId, $"تسوية مقاصة رقم {c.ClearingNumber}");

            var tradeIns = await _context.TradeInTransactions
                .AsNoTracking()
                .Where(t => t.JournalEntryId.HasValue && entryIds.Contains(t.JournalEntryId.Value))
                .Select(t => new { JournalEntryId = t.JournalEntryId!.Value, t.TransactionNumber })
                .ToListAsync(cancellationToken);
            foreach (var t in tradeIns)
                depMap.TryAdd(t.JournalEntryId, $"عملية مقايضة رقم {t.TransactionNumber}");

            foreach (var e in entries)
            {
                if (depMap.TryGetValue(e.Id, out var desc))
                {
                    e.HasDependentTransactions = true;
                    e.DependentTransactionDescription = desc;
                }
            }
        }

        return new PagedResult<JournalEntryDto>(entries, totalItems, request.PageNumber, request.PageSize);
    }
}

public sealed class JournalEntryExportRow
{
    public string EntryNumber { get; set; } = string.Empty;
    public DateTime EntryDate { get; set; }
    public JournalEntryStatus Status { get; set; }
    public string EntryDescription { get; set; } = string.Empty;
    public string? Reference { get; set; }
    public string CurrencyCode { get; set; } = string.Empty;
    public decimal ExchangeRate { get; set; }
    public int LineOrder { get; set; }
    public string AccountCode { get; set; } = string.Empty;
    public string AccountNameAr { get; set; } = string.Empty;
    public decimal DebitAmount { get; set; }
    public decimal CreditAmount { get; set; }
    public string? LineDescription { get; set; }
    public string? CostCenterName { get; set; }
    public string? CustomerName { get; set; }
    public string? VendorName { get; set; }
}

public sealed class GetJournalEntriesForExportQuery : IRequest<List<JournalEntryExportRow>>
{
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public JournalEntryStatus? Status { get; set; }
    public string? CurrentUserId { get; set; }
}

public sealed class GetJournalEntriesForExportQueryHandler : IRequestHandler<GetJournalEntriesForExportQuery, List<JournalEntryExportRow>>
{
    private readonly IERPDbContext _context;
    public GetJournalEntriesForExportQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<JournalEntryExportRow>> Handle(GetJournalEntriesForExportQuery request, CancellationToken cancellationToken)
    {
        var query = _context.JournalEntryLines
            .AsNoTracking()
            .AsQueryable();

        if (request.FromDate.HasValue)
            query = query.Where(l => l.JournalEntry.EntryDate >= request.FromDate.Value.Date);
        if (request.ToDate.HasValue)
            query = query.Where(l => l.JournalEntry.EntryDate < request.ToDate.Value.Date.AddDays(1));
        if (request.Status.HasValue)
            query = query.Where(l => l.JournalEntry.Status == request.Status.Value);
        if (!string.IsNullOrEmpty(request.CurrentUserId))
            query = query.Where(l => l.JournalEntry.Lines.All(x => _context.UserAccounts.Any(ua => ua.AccountId == x.AccountId && ua.UserId == request.CurrentUserId)));

        return await query
            .OrderByDescending(l => l.JournalEntry.EntryDate)
            .ThenByDescending(l => l.JournalEntry.EntryNumber)
            .ThenBy(l => l.LineOrder)
            .Select(l => new JournalEntryExportRow
            {
                EntryNumber = l.JournalEntry.EntryNumber,
                EntryDate = l.JournalEntry.EntryDate,
                Status = l.JournalEntry.Status,
                EntryDescription = l.JournalEntry.Description,
                Reference = l.JournalEntry.Reference,
                CurrencyCode = l.JournalEntry.Currency != null ? l.JournalEntry.Currency.Code : "",
                ExchangeRate = l.JournalEntry.ExchangeRate,
                LineOrder = l.LineOrder,
                AccountCode = l.Account.AccountCode,
                AccountNameAr = l.Account.AccountNameAr,
                DebitAmount = l.DebitAmount,
                CreditAmount = l.CreditAmount,
                LineDescription = l.Description,
                CostCenterName = l.CostCenter != null ? (l.CostCenter.Code + " - " + l.CostCenter.NameAr) : null,
                CustomerName = l.Customer != null ? (l.Customer.Code + " - " + l.Customer.NameAr) : null,
                VendorName = l.Vendor != null ? (l.Vendor.Code + " - " + l.Vendor.NameAr) : null
            })
            .ToListAsync(cancellationToken);
    }
}
