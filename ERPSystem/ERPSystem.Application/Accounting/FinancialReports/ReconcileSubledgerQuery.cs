using ERPSystem.Application.Accounting.Services;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.FinancialReports;

public class GetSubledgerReconciliationQuery : IRequest<SubledgerReconciliationResult>
{
    public DateTime AsOfDate { get; set; } = DateTime.Today;
    public bool OnlyDiscrepancies { get; set; } = true;
}

public class PartyReconciliationRow
{
    public string PartyType { get; set; } = string.Empty; // Customer | Vendor
    public int PartyId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string ControlAccountCode { get; set; } = string.Empty;
    public string ControlAccountName { get; set; } = string.Empty;
    public decimal StoredBalance { get; set; }
    public decimal ComputedGlBalance { get; set; }
    public decimal Difference => StoredBalance - ComputedGlBalance;
}

public class UnlinkedControlLineDto
{
    public int JournalEntryId { get; set; }
    public string EntryNumber { get; set; } = string.Empty;
    public DateTime EntryDate { get; set; }
    public string AccountCode { get; set; } = string.Empty;
    public string AccountNameAr { get; set; } = string.Empty;
    public string ControlType { get; set; } = string.Empty;
    public decimal Debit { get; set; }
    public decimal Credit { get; set; }
    public string Description { get; set; } = string.Empty;
}

public class SubledgerReconciliationResult
{
    public DateTime AsOfDate { get; set; }
    public decimal CustomerControlGlTotal { get; set; }
    public decimal CustomerSubledgerGlTotal { get; set; }
    public decimal CustomerStoredBalanceTotal { get; set; }
    public decimal CustomerControlVariance => CustomerControlGlTotal - CustomerSubledgerGlTotal;
    public decimal CustomerStoredVariance => CustomerStoredBalanceTotal - CustomerSubledgerGlTotal;

    public decimal VendorControlGlTotal { get; set; }
    public decimal VendorSubledgerGlTotal { get; set; }
    public decimal VendorStoredBalanceTotal { get; set; }
    public decimal VendorControlVariance => VendorControlGlTotal - VendorSubledgerGlTotal;
    public decimal VendorStoredVariance => VendorStoredBalanceTotal - VendorSubledgerGlTotal;

    public List<PartyReconciliationRow> PartyRows { get; set; } = new();
    public List<UnlinkedControlLineDto> UnlinkedControlLines { get; set; } = new();
}

public class GetSubledgerReconciliationQueryHandler : IRequestHandler<GetSubledgerReconciliationQuery, SubledgerReconciliationResult>
{
    private readonly IERPDbContext _context;

    public GetSubledgerReconciliationQueryHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<SubledgerReconciliationResult> Handle(GetSubledgerReconciliationQuery request, CancellationToken cancellationToken)
    {
        var asOfDate = request.AsOfDate.Date;
        var toDateExclusive = AccountingTreeHelper.EndOfDayExclusive(asOfDate);

        var excludedOpeningJeIds = await AccountingTreeHelper.GetExcludedOpeningJournalEntryIdsAsync(_context, cancellationToken);
        var baselineStart = await AccountingTreeHelper.GetOpeningBaselineStartDateAsync(_context, asOfDate, cancellationToken);

        var customers = await _context.Customers
            .AsNoTracking()
            .Include(c => c.Account)
            .ToListAsync(cancellationToken);

        var vendors = await _context.Vendors
            .AsNoTracking()
            .Include(v => v.Account)
            .ToListAsync(cancellationToken);

        var customerControlAccIds = customers.Where(c => c.AccountId.HasValue).Select(c => c.AccountId!.Value).Distinct().ToList();
        var vendorControlAccIds = vendors.Where(v => v.AccountId.HasValue).Select(v => v.AccountId!.Value).Distinct().ToList();
        var allControlAccIds = customerControlAccIds.Union(vendorControlAccIds).Distinct().ToList();

        var controlAccounts = await _context.Accounts
            .AsNoTracking()
            .Where(a => allControlAccIds.Contains(a.Id))
            .ToListAsync(cancellationToken);

        var openingMap = await AccountingTreeHelper.GetOpeningBalancesByAccountAsync(_context, controlAccounts, asOfDate, null, cancellationToken);
        var customerDedicatedOpening = await PartySubledgerHelper.GetDedicatedCustomerOpeningBalancesAsync(_context, customers, asOfDate, null, cancellationToken);
        var vendorDedicatedOpening = await PartySubledgerHelper.GetDedicatedVendorOpeningBalancesAsync(_context, vendors, asOfDate, null, cancellationToken);

        var postedQuery = _context.JournalEntryLines
            .AsNoTracking()
            .Include(l => l.JournalEntry)
            .Include(l => l.Account)
            .Where(l => l.JournalEntry.Status == JournalEntryStatus.Posted
                     && !excludedOpeningJeIds.Contains(l.JournalEntryId)
                     && l.JournalEntry.EntryDate < toDateExclusive);

        if (baselineStart.HasValue)
            postedQuery = postedQuery.Where(l => l.JournalEntry.EntryDate >= baselineStart.Value);

        var partyLines = await postedQuery
            .Where(l => l.CustomerId != null || l.VendorId != null || allControlAccIds.Contains(l.AccountId))
            .ToListAsync(cancellationToken);

        decimal GetDebit(Domain.Accounting.Entities.JournalEntryLine l) => l.BaseDebitAmount != 0 ? l.BaseDebitAmount : l.DebitAmount;
        decimal GetCredit(Domain.Accounting.Entities.JournalEntryLine l) => l.BaseCreditAmount != 0 ? l.BaseCreditAmount : l.CreditAmount;

        // Customer Control GL Total
        decimal customerControlGl = 0m;
        foreach (var accId in customerControlAccIds)
        {
            if (openingMap.TryGetValue(accId, out var ob))
                customerControlGl += ob.Debit - ob.Credit;
            customerControlGl += partyLines.Where(l => l.AccountId == accId).Sum(l => GetDebit(l) - GetCredit(l));
        }

        // Vendor Control GL Total (credit-normal)
        decimal vendorControlGl = 0m;
        foreach (var accId in vendorControlAccIds)
        {
            if (openingMap.TryGetValue(accId, out var ob))
                vendorControlGl += ob.Credit - ob.Debit;
            vendorControlGl += partyLines.Where(l => l.AccountId == accId).Sum(l => GetCredit(l) - GetDebit(l));
        }

        var partyRows = new List<PartyReconciliationRow>();
        decimal customerSubledgerTotal = 0m;
        decimal vendorSubledgerTotal = 0m;

        foreach (var c in customers)
        {
            decimal computed = 0m;
            if (customerDedicatedOpening.TryGetValue(c.Id, out var ob))
                computed += ob.Debit - ob.Credit;
            computed += partyLines.Where(l => l.CustomerId == c.Id).Sum(l => GetDebit(l) - GetCredit(l));
            customerSubledgerTotal += computed;

            if (!request.OnlyDiscrepancies || Math.Abs(c.Balance - computed) >= 0.01m)
            {
                partyRows.Add(new PartyReconciliationRow
                {
                    PartyType = "Customer",
                    PartyId = c.Id,
                    Code = c.Code,
                    NameAr = c.NameAr,
                    ControlAccountCode = c.Account?.AccountCode ?? "-",
                    ControlAccountName = c.Account?.AccountNameAr ?? "غير محدد",
                    StoredBalance = c.Balance,
                    ComputedGlBalance = computed
                });
            }
        }

        foreach (var v in vendors)
        {
            decimal computed = 0m;
            if (vendorDedicatedOpening.TryGetValue(v.Id, out var ob))
                computed += ob.Credit - ob.Debit;
            computed += partyLines.Where(l => l.VendorId == v.Id).Sum(l => GetCredit(l) - GetDebit(l));
            vendorSubledgerTotal += computed;

            if (!request.OnlyDiscrepancies || Math.Abs(v.Balance - computed) >= 0.01m)
            {
                partyRows.Add(new PartyReconciliationRow
                {
                    PartyType = "Vendor",
                    PartyId = v.Id,
                    Code = v.Code,
                    NameAr = v.NameAr,
                    ControlAccountCode = v.Account?.AccountCode ?? "-",
                    ControlAccountName = v.Account?.AccountNameAr ?? "غير محدد",
                    StoredBalance = v.Balance,
                    ComputedGlBalance = computed
                });
            }
        }

        var unlinkedLines = partyLines
            .Where(l => l.CustomerId == null && l.VendorId == null && allControlAccIds.Contains(l.AccountId))
            .OrderByDescending(l => l.JournalEntry.EntryDate)
            .Select(l => new UnlinkedControlLineDto
            {
                JournalEntryId = l.JournalEntryId,
                EntryNumber = l.JournalEntry.EntryNumber,
                EntryDate = l.JournalEntry.EntryDate,
                AccountCode = l.Account.AccountCode,
                AccountNameAr = l.Account.AccountNameAr,
                ControlType = customerControlAccIds.Contains(l.AccountId) && vendorControlAccIds.Contains(l.AccountId)
                    ? "عملاء / موردون"
                    : customerControlAccIds.Contains(l.AccountId) ? "عملاء" : "موردون",
                Debit = GetDebit(l),
                Credit = GetCredit(l),
                Description = string.IsNullOrWhiteSpace(l.Description) ? l.JournalEntry.Description : l.Description
            })
            .ToList();

        return new SubledgerReconciliationResult
        {
            AsOfDate = asOfDate,
            CustomerControlGlTotal = customerControlGl,
            CustomerSubledgerGlTotal = customerSubledgerTotal,
            CustomerStoredBalanceTotal = customers.Sum(c => c.Balance),
            VendorControlGlTotal = vendorControlGl,
            VendorSubledgerGlTotal = vendorSubledgerTotal,
            VendorStoredBalanceTotal = vendors.Sum(v => v.Balance),
            PartyRows = partyRows.OrderByDescending(r => Math.Abs(r.Difference)).ThenBy(r => r.Code).ToList(),
            UnlinkedControlLines = unlinkedLines
        };
    }
}
