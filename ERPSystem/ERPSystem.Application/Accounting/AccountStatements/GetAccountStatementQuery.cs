using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Enums;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Inventory.Entities;
using ERPSystem.Domain.Inventory.Enums;
using ERPSystem.Domain.HR.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Linq;

namespace ERPSystem.Application.Accounting.AccountStatements;

public class GetAccountStatementQuery : IRequest<AccountStatementResult>
{
    public int AccountId { get; set; }
    public DateTime FromDate { get; set; }
    public DateTime ToDate { get; set; }
    public string? CurrentUserId { get; set; }
}

public class AccountStatementResult
{
    public int AccountId { get; set; }
    public string AccountCode { get; set; } = string.Empty;
    public string AccountNameAr { get; set; } = string.Empty;
    public int AccountNature { get; set; } // 1=Debit, 2=Credit
    public decimal OpeningBalance { get; set; }
    public decimal TotalDebit { get; set; }
    public decimal TotalCredit { get; set; }
    public decimal ClosingBalance { get; set; }
    public List<AccountStatementLine> Lines { get; set; } = new();
}

public class AccountStatementLine
{
    public DateTime Date { get; set; }
    public string EntryNumber { get; set; } = string.Empty;
    public int EntryId { get; set; }
    public string Description { get; set; } = string.Empty;
    public decimal Debit { get; set; }
    public decimal Credit { get; set; }
    public decimal RunningBalance { get; set; }
    public string? CostCenterName { get; set; }
    public string? CurrencyName { get; set; }
    public decimal ExchangeRate { get; set; }
    public string? CustomerName { get; set; }
    public string? VendorName { get; set; }
    public string Source { get; set; } = string.Empty;
}

public class GetAccountStatementQueryHandler : IRequestHandler<GetAccountStatementQuery, AccountStatementResult>
{
    private readonly IERPDbContext _context;
    public GetAccountStatementQueryHandler(IERPDbContext context) => _context = context;

    public async Task<AccountStatementResult> Handle(GetAccountStatementQuery request, CancellationToken cancellationToken)
    {
        var account = await _context.Accounts.FindAsync(new object[] { request.AccountId }, cancellationToken);
        if (account == null) throw new Exception("الحساب غير موجود.");

        // RLS Authorization check
        if (!string.IsNullOrEmpty(request.CurrentUserId))
        {
            var hasAccess = await _context.UserAccounts.AnyAsync(ua => ua.AccountId == request.AccountId && ua.UserId == request.CurrentUserId, cancellationToken);
            if (!hasAccess)
                throw new Exception("غير مصرح لك بالوصول لكشف حساب هذا الحساب.");
        }

        // Determine balance sign based on account nature
        // Debit nature: balance = Debit - Credit (positive = debit balance)
        // Credit nature: balance = Credit - Debit (positive = credit balance)
        bool isDebitNature = account.AccountNature == AccountNature.Debit;

        // Get opening balance: account's initial opening balance + sum of all posted entries BEFORE fromDate
        var openingLines = await _context.JournalEntryLines
            .Include(l => l.JournalEntry)
            .Where(l => l.AccountId == request.AccountId
                     && l.JournalEntry.Status == JournalEntryStatus.Posted
                     && l.JournalEntry.EntryDate < request.FromDate)
            .ToListAsync(cancellationToken);

        var openingDebit = openingLines.Sum(l => l.DebitAmount);
        var openingCredit = openingLines.Sum(l => l.CreditAmount);
        // Include account's OpeningBalance + movements before period (accounting for account nature)
        decimal openingBalance = (account.AccountNature == AccountNature.Debit ? account.OpeningBalance : -account.OpeningBalance) 
                                 + (openingDebit - openingCredit);

        // Get period entries
        var periodLines = await _context.JournalEntryLines
            .Include(l => l.JournalEntry)
                .ThenInclude(j => j.Currency)
            .Include(l => l.CostCenter)
            .Include(l => l.Customer)
            .Include(l => l.Vendor)
            .Where(l => l.AccountId == request.AccountId
                     && l.JournalEntry.Status == JournalEntryStatus.Posted
                     && l.JournalEntry.EntryDate >= request.FromDate
                     && l.JournalEntry.EntryDate <= request.ToDate)
            .OrderBy(l => l.JournalEntry.EntryDate)
            .ThenBy(l => l.JournalEntry.EntryNumber)
            .ToListAsync(cancellationToken);

        // Fetch distinct journal entry IDs to map sources in bulk
        var entryIds = periodLines
            .Select(l => l.JournalEntry.Id)
            .Distinct()
            .ToList();

        // 1. Fetch Vouchers
        var vouchers = await _context.Vouchers
            .Where(v => v.JournalEntryId.HasValue && entryIds.Contains(v.JournalEntryId.Value))
            .ToListAsync(cancellationToken);

        // 2. Fetch InventoryMovements
        var inventoryMovements = await _context.InventoryMovements
            .Where(im => im.JournalEntryId.HasValue && entryIds.Contains(im.JournalEntryId.Value))
            .ToListAsync(cancellationToken);

        // 3. Fetch Payrolls
        var payrolls = await _context.Payrolls
            .Where(p => p.JournalEntryId.HasValue && entryIds.Contains(p.JournalEntryId.Value))
            .ToListAsync(cancellationToken);

        // Create lookups to map JournalEntryId safely to the specific source document
        var voucherLookup = vouchers
            .GroupBy(v => v.JournalEntryId!.Value)
            .ToDictionary(g => g.Key, g => g.First());

        var movementLookup = inventoryMovements
            .GroupBy(im => im.JournalEntryId!.Value)
            .ToDictionary(g => g.Key, g => g.First());

        var payrollLookup = payrolls
            .GroupBy(p => p.JournalEntryId!.Value)
            .ToDictionary(g => g.Key, g => g.First());

        decimal runningBalance = openingBalance;
        var resultLines = new List<AccountStatementLine>();

        foreach (var line in periodLines)
        {
            runningBalance += line.DebitAmount - line.CreditAmount;
            
            int entryId = line.JournalEntry.Id;
            string source = "";

            if (voucherLookup.TryGetValue(entryId, out var voucher))
            {
                string voucherTypeName = voucher.VoucherType == VoucherType.Receipt ? "سند قبض" : "سند صرف";
                source = $"{voucherTypeName} ({voucher.VoucherNumber})";
            }
            else if (movementLookup.TryGetValue(entryId, out var im))
            {
                string movementTypeName = im.MovementType switch
                {
                    MovementType.GoodsReceipt => "إذن استلام",
                    MovementType.StockAddition => "إذن إضافة",
                    MovementType.GoodsIssue => "إذن صرف",
                    MovementType.StockTransfer => "تحويل مخزني",
                    MovementType.PurchaseReturn => "مرتد مشتريات",
                    MovementType.SalesReturn => "مرتد مبيعات",
                    MovementType.ShortageAdjustment => "تسوية عجز",
                    MovementType.OverageAdjustment => "تسوية فائض",
                    MovementType.OpeningBalance => "رصيد افتتاحي",
                    _ => "حركة مخزنية"
                };
                source = $"{movementTypeName} ({im.MovementNumber})";
            }
            else if (payrollLookup.TryGetValue(entryId, out var payroll))
            {
                source = $"مسير رواتب ({payroll.PeriodName})";
            }
            else
            {
                source = $"قيد يومية ({line.JournalEntry.EntryNumber})";
            }

            resultLines.Add(new AccountStatementLine
            {
                Date = line.JournalEntry.EntryDate,
                EntryNumber = line.JournalEntry.EntryNumber,
                EntryId = line.JournalEntry.Id,
                Description = line.Description ?? line.JournalEntry.Description,
                Debit = line.DebitAmount,
                Credit = line.CreditAmount,
                RunningBalance = runningBalance,
                CostCenterName = line.CostCenter?.NameAr,
                CurrencyName = line.JournalEntry.Currency?.Code,
                ExchangeRate = line.JournalEntry.ExchangeRate,
                CustomerName = line.Customer?.NameAr,
                VendorName = line.Vendor?.NameAr,
                Source = source
            });
        }

        return new AccountStatementResult
        {
            AccountId = account.Id,
            AccountCode = account.AccountCode,
            AccountNameAr = account.AccountNameAr,
            AccountNature = (int)account.AccountNature,
            OpeningBalance = openingBalance,
            TotalDebit = periodLines.Sum(l => l.DebitAmount),
            TotalCredit = periodLines.Sum(l => l.CreditAmount),
            ClosingBalance = runningBalance,
            Lines = resultLines
        };
    }
}
