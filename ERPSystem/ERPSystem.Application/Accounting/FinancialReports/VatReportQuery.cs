using ERPSystem.Application.Accounting.Services;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Enums;
using ERPSystem.Domain.POS.Enums;
using ERPSystem.Domain.Procurement.Enums;
using ERPSystem.Domain.Sales.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.FinancialReports;

public class GetVatReturnQuery : IRequest<VatReturnResult>
{
    public DateTime FromDate { get; set; }
    public DateTime ToDate { get; set; }
}

public class VatReturnSectionRow
{
    public string Category { get; set; } = string.Empty;
    public int DocumentCount { get; set; }
    public decimal TaxableAmount { get; set; }
    public decimal VatAmount { get; set; }
}

public class VatReturnResult
{
    public DateTime FromDate { get; set; }
    public DateTime ToDate { get; set; }

    public List<VatReturnSectionRow> OutputVatRows { get; set; } = new();
    public decimal TotalOutputTaxable { get; set; }
    public decimal TotalOutputVat { get; set; }

    public List<VatReturnSectionRow> InputVatRows { get; set; } = new();
    public decimal TotalInputTaxable { get; set; }
    public decimal TotalInputVat { get; set; }

    public decimal NetVatPayable => TotalOutputVat - TotalInputVat;

    public decimal GlOutputTaxNet { get; set; }
    public decimal GlInputTaxNet { get; set; }
    public decimal GlNetVat => GlOutputTaxNet - GlInputTaxNet;
}

public class GetVatReturnQueryHandler : IRequestHandler<GetVatReturnQuery, VatReturnResult>
{
    private readonly IERPDbContext _context;

    public GetVatReturnQueryHandler(IERPDbContext context) => _context = context;

    public async Task<VatReturnResult> Handle(GetVatReturnQuery request, CancellationToken cancellationToken)
    {
        var fromDate = request.FromDate.Date;
        var toDateExclusive = AccountingTreeHelper.EndOfDayExclusive(request.ToDate);

        var salesInvoices = await _context.SalesInvoices
            .AsNoTracking()
            .Where(s => s.Status != SalesInvoiceStatus.Draft
                     && s.Status != SalesInvoiceStatus.Cancelled
                     && s.InvoiceDate >= fromDate
                     && s.InvoiceDate < toDateExclusive)
            .Select(s => new { s.InvoiceType, Taxable = s.SubTotal - s.DiscountAmount, s.TaxAmount })
            .ToListAsync(cancellationToken);

        var stdSales = salesInvoices.Where(s => s.InvoiceType != SalesInvoiceType.Return).ToList();
        var retSales = salesInvoices.Where(s => s.InvoiceType == SalesInvoiceType.Return).ToList();

        var posOrders = await _context.PosOrders
            .AsNoTracking()
            .Where(p => p.Status != PosOrderStatus.Draft
                     && p.Status != PosOrderStatus.Cancelled
                     && p.OrderDate >= fromDate
                     && p.OrderDate < toDateExclusive)
            .Select(p => new { p.Type, Taxable = p.TaxableAmount != 0 ? p.TaxableAmount : (p.SubTotal - p.DiscountAmount), p.TaxAmount })
            .ToListAsync(cancellationToken);

        var stdPos = posOrders.Where(p => p.Type != PosOrderType.Refund).ToList();
        var retPos = posOrders.Where(p => p.Type == PosOrderType.Refund).ToList();

        var outputRows = new List<VatReturnSectionRow>
        {
            new VatReturnSectionRow
            {
                Category = "فواتير المبيعات التجارية",
                DocumentCount = stdSales.Count,
                TaxableAmount = stdSales.Sum(x => x.Taxable),
                VatAmount = stdSales.Sum(x => x.TaxAmount)
            },
            new VatReturnSectionRow
            {
                Category = "مرتجعات المبيعات التجارية (تخفيض)",
                DocumentCount = retSales.Count,
                TaxableAmount = -retSales.Sum(x => x.Taxable),
                VatAmount = -retSales.Sum(x => x.TaxAmount)
            },
            new VatReturnSectionRow
            {
                Category = "مبيعات نقاط البيع (POS)",
                DocumentCount = stdPos.Count,
                TaxableAmount = stdPos.Sum(x => x.Taxable),
                VatAmount = stdPos.Sum(x => x.TaxAmount)
            },
            new VatReturnSectionRow
            {
                Category = "مرتجعات نقاط البيع (تخفيض)",
                DocumentCount = retPos.Count,
                TaxableAmount = -retPos.Sum(x => x.Taxable),
                VatAmount = -retPos.Sum(x => x.TaxAmount)
            }
        };

        var purchaseInvoices = await _context.PurchaseInvoices
            .AsNoTracking()
            .Where(p => p.Status == PurchaseInvoiceStatus.Posted
                     && p.InvoiceDate >= fromDate
                     && p.InvoiceDate < toDateExclusive)
            .Select(p => new
            {
                p.InvoiceType,
                Rate = p.ExchangeRate > 0 ? p.ExchangeRate : 1m,
                Taxable = p.SubTotal - p.DiscountAmount,
                p.TaxAmount
            })
            .ToListAsync(cancellationToken);

        var stdPurch = purchaseInvoices.Where(p => p.InvoiceType != PurchaseInvoiceType.Return).ToList();
        var retPurch = purchaseInvoices.Where(p => p.InvoiceType == PurchaseInvoiceType.Return).ToList();

        var inputRows = new List<VatReturnSectionRow>
        {
            new VatReturnSectionRow
            {
                Category = "فواتير المشتريات المرحلة",
                DocumentCount = stdPurch.Count,
                TaxableAmount = stdPurch.Sum(x => Math.Round(x.Taxable * x.Rate, 4)),
                VatAmount = stdPurch.Sum(x => Math.Round(x.TaxAmount * x.Rate, 4))
            },
            new VatReturnSectionRow
            {
                Category = "مرتجعات المشتريات المرحلة (تخفيض)",
                DocumentCount = retPurch.Count,
                TaxableAmount = -retPurch.Sum(x => Math.Round(x.Taxable * x.Rate, 4)),
                VatAmount = -retPurch.Sum(x => Math.Round(x.TaxAmount * x.Rate, 4))
            }
        };

        // Optional GL comparison using configured tax accounts
        var sysSettings = await _context.SystemSettings.AsNoTracking().ToDictionaryAsync(s => s.Key, s => s.Value, cancellationToken);
        var branchTaxAccs = await _context.Branches.AsNoTracking().Where(b => b.TaxAccountId.HasValue).Select(b => b.TaxAccountId!.Value).ToListAsync(cancellationToken);

        var outputTaxAccIds = new HashSet<int>(branchTaxAccs);
        foreach (var key in new[] { "POSTaxAccountId", "TaxAccountId", "SalesTaxAccountId" })
        {
            if (sysSettings.TryGetValue(key, out var val) && int.TryParse(val, out var id) && id > 0)
                outputTaxAccIds.Add(id);
        }

        var inputTaxAccIds = new HashSet<int>();
        if (sysSettings.TryGetValue("PurchaseTaxAccountId", out var pVal) && int.TryParse(pVal, out var pId) && pId > 0)
            inputTaxAccIds.Add(pId);

        var excludedJeIds = await AccountingTreeHelper.GetExcludedOpeningJournalEntryIdsAsync(_context, cancellationToken);
        var allTaxAccIds = outputTaxAccIds.Union(inputTaxAccIds).ToList();

        decimal glOutput = 0m;
        decimal glInput = 0m;
        if (allTaxAccIds.Any())
        {
            var taxLines = await _context.JournalEntryLines
                .AsNoTracking()
                .Where(l => allTaxAccIds.Contains(l.AccountId)
                         && l.JournalEntry.Status == JournalEntryStatus.Posted
                         && !excludedJeIds.Contains(l.JournalEntryId)
                         && l.JournalEntry.EntryDate >= fromDate
                         && l.JournalEntry.EntryDate < toDateExclusive)
                .Select(l => new
                {
                    l.AccountId,
                    Debit = l.BaseDebitAmount != 0 ? l.BaseDebitAmount : l.DebitAmount,
                    Credit = l.BaseCreditAmount != 0 ? l.BaseCreditAmount : l.CreditAmount
                })
                .ToListAsync(cancellationToken);

            // Note: If the same GL account is shared for both Output & Input tax, Credit - Debit gives net Output - Input automatically
            foreach (var l in taxLines)
            {
                if (inputTaxAccIds.Contains(l.AccountId) && !outputTaxAccIds.Contains(l.AccountId))
                    glInput += (l.Debit - l.Credit);
                else
                    glOutput += (l.Credit - l.Debit);
            }
        }

        return new VatReturnResult
        {
            FromDate = fromDate,
            ToDate = request.ToDate.Date,
            OutputVatRows = outputRows,
            TotalOutputTaxable = outputRows.Sum(r => r.TaxableAmount),
            TotalOutputVat = outputRows.Sum(r => r.VatAmount),
            InputVatRows = inputRows,
            TotalInputTaxable = inputRows.Sum(r => r.TaxableAmount),
            TotalInputVat = inputRows.Sum(r => r.VatAmount),
            GlOutputTaxNet = glOutput,
            GlInputTaxNet = glInput
        };
    }
}
