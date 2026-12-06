using System;
using System.Threading;
using System.Threading.Tasks;
using ERPSystem.Application.Accounting.Services;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Sales.Entities;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Sales.Commands;

public class CreateClearingCommand : IRequest<int>
{
    public int CustomerId { get; set; }
    public int VendorId { get; set; }
    public decimal Amount { get; set; }
    public string? Notes { get; set; }
}

public class CreateClearingCommandHandler : IRequestHandler<CreateClearingCommand, int>
{
    private readonly IERPDbContext _context;
    public CreateClearingCommandHandler(IERPDbContext context) => _context = context;

    public async Task<int> Handle(CreateClearingCommand request, CancellationToken cancellationToken)
    {
        var customer = await _context.Customers.FindAsync(new object[] { request.CustomerId }, cancellationToken)
            ?? throw new Exception("العميل غير موجود.");

        var vendor = await _context.Vendors.FindAsync(new object[] { request.VendorId }, cancellationToken)
            ?? throw new Exception("المورد غير موجود.");

        // Check if customer and vendor are linked
        if (customer.LinkedVendorId != request.VendorId)
        {
            throw new Exception("هذا العميل غير مرتبط بهذا المورد. لا يمكن إجراء مقاصة إلا للحسابات المرتبطة.");
        }

        if (request.Amount <= 0)
            throw new Exception("يجب أن تكون قيمة المقاصة أكبر من الصفر.");

        // Generate clearing transaction number
        var settings = await _context.SalesSettings.FirstOrDefaultAsync(cancellationToken);
        var prefix = settings?.ClearingPrefix ?? "CLR-";
        var todayStr = DateTime.Today.ToString("yyyyMMdd");
        var count = await _context.ClearingTransactions.CountAsync(c => c.ClearingNumber.StartsWith($"{prefix}{todayStr}"), cancellationToken);
        var clearingNumber = $"{prefix}{todayStr}-{(count + 1):D3}";

        var transaction = new ClearingTransaction
        {
            ClearingNumber = clearingNumber,
            TransactionDate = DateTime.Today,
            Amount = request.Amount,
            CustomerId = request.CustomerId,
            VendorId = request.VendorId,
            Notes = request.Notes,
            CreatedAt = DateTime.UtcNow
        };

        // Generate journal entry (Draft)
        var jeNumber = await AccountingTreeHelper.GetNextJournalEntryNumberAsync(_context, cancellationToken);
        var fiscalPeriod = await AccountingTreeHelper.GetOpenFiscalPeriodAsync(_context, DateTime.Today, cancellationToken);

        var baseCurrency = await _context.Currencies.FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken)
            ?? throw new Exception("العملة الأساسية للنظام غير محددة.");

        var journalEntry = new JournalEntry
        {
            EntryNumber = jeNumber,
            EntryDate = DateTime.Today,
            Description = $"قيد مقاصة بين العميل {customer.NameAr} والمورد {vendor.NameAr}",
            Reference = clearingNumber,
            Status = JournalEntryStatus.Draft, // Draft
            FiscalPeriodId = fiscalPeriod.Id,
            CurrencyId = baseCurrency.Id,
            ExchangeRate = 1m,
            CreatedAt = DateTime.UtcNow
        };

        // Debit: Vendor Account (associated with Vendor)
        var vendorAccountId = vendor.AccountId;
        if (vendorAccountId == null || vendorAccountId == 0)
        {
            var systemSettings = await _context.SystemSettings.ToDictionaryAsync(s => s.Key, s => s.Value, cancellationToken);
            var defaultVendAccStr = systemSettings.GetValueOrDefault("VendorPayableAccountId") ?? "2101"; // fallback
            if (int.TryParse(defaultVendAccStr, out var id)) vendorAccountId = id;
            else throw new Exception("حساب ذمم الموردين الافتراضي غير محدد.");
        }

        journalEntry.Lines.Add(new JournalEntryLine
        {
            AccountId = (int)vendorAccountId,
            VendorId = request.VendorId,
            DebitAmount = request.Amount,
            CreditAmount = 0m,
            BaseDebitAmount = request.Amount,
            BaseCreditAmount = 0m,
            Description = $"تسوية مقاصة متبادلة - مستند رقم {clearingNumber}",
            LineOrder = 1
        });

        // Credit: Customer Account (associated with Customer)
        var customerAccountId = customer.AccountId;
        if (customerAccountId == null || customerAccountId == 0)
        {
            var systemSettings = await _context.SystemSettings.ToDictionaryAsync(s => s.Key, s => s.Value, cancellationToken);
            var defaultCustAccStr = systemSettings.GetValueOrDefault("CustomerReceivableAccountId") ?? "1103"; // fallback
            if (int.TryParse(defaultCustAccStr, out var id)) customerAccountId = id;
            else throw new Exception("حساب ذمم العملاء الافتراضي غير محدد.");
        }

        journalEntry.Lines.Add(new JournalEntryLine
        {
            AccountId = (int)customerAccountId,
            CustomerId = request.CustomerId,
            DebitAmount = 0m,
            CreditAmount = request.Amount,
            BaseDebitAmount = 0m,
            BaseCreditAmount = request.Amount,
            Description = $"تسوية مقاصة متبادلة - مستند رقم {clearingNumber}",
            LineOrder = 2
        });

        _context.JournalEntries.Add(journalEntry);
        transaction.JournalEntry = journalEntry;

        // Update balances
        customer.Balance -= request.Amount;
        vendor.Balance -= request.Amount;

        // Ledger logs
        _context.CustomerLedgers.Add(new CustomerLedger
        {
            CustomerId = request.CustomerId,
            TransactionDate = DateTime.Today,
            TransactionType = "Clearing",
            ReferenceNumber = clearingNumber,
            ReferenceId = transaction.Id,
            Debit = 0m,
            Credit = request.Amount,
            RunningBalance = customer.Balance,
            Notes = $"مقاصة متبادلة مع المورد {vendor.NameAr}",
            CreatedAt = DateTime.UtcNow
        });

        _context.VendorLedgers.Add(new VendorLedger
        {
            VendorId = request.VendorId,
            TransactionDate = DateTime.Today,
            TransactionType = "Clearing",
            ReferenceNumber = clearingNumber,
            ReferenceId = transaction.Id,
            Debit = request.Amount,
            Credit = 0m,
            RunningBalance = vendor.Balance,
            Notes = $"مقاصة متبادلة مع العميل {customer.NameAr}",
            CreatedAt = DateTime.UtcNow
        });

        _context.ClearingTransactions.Add(transaction);
        await _context.SaveChangesAsync(cancellationToken);
        return transaction.Id;
    }
}
