using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ERPSystem.Application.Accounting.Services;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Sales.Entities;
using ERPSystem.Domain.Sales.Enums;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Sales.Commands;

// Collect installment payments
public class CollectInstallmentCommand : IRequest<bool>
{
    public int CustomerId { get; set; }
    public decimal Amount { get; set; }
    public int PaymentMethodId { get; set; } // Cash or bank
    public string? Reference { get; set; }
    public string? Notes { get; set; }
    
    // Optional: pay a specific installment schedule
    public int? SpecificInstallmentId { get; set; }
}

public class CollectInstallmentCommandHandler : IRequestHandler<CollectInstallmentCommand, bool>
{
    private readonly IERPDbContext _context;
    public CollectInstallmentCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(CollectInstallmentCommand request, CancellationToken cancellationToken)
    {
        var customer = await _context.Customers.FindAsync(new object[] { request.CustomerId }, cancellationToken)
            ?? throw new Exception("العميل غير موجود.");

        if (request.Amount <= 0)
            throw new Exception("يجب أن يكون مبلغ التحصيل أكبر من الصفر.");

        var method = await _context.PaymentMethods.FindAsync(new object[] { request.PaymentMethodId }, cancellationToken)
            ?? throw new Exception("طريقة الدفع غير موجودة.");

        decimal amountLeft = request.Amount;

        if (request.SpecificInstallmentId.HasValue)
        {
            var ins = await _context.InstallmentSchedules
                .Include(i => i.SalesInvoice)
                .FirstOrDefaultAsync(i => i.Id == request.SpecificInstallmentId.Value, cancellationToken)
                ?? throw new Exception("القسط المحدد غير موجود.");

            if (ins.Status == InstallmentStatus.Paid)
                throw new Exception("هذا القسط مدفوع بالفعل.");

            var payAmt = Math.Min(amountLeft, ins.RemainingAmount);
            ins.PaidAmount += payAmt;
            ins.PaidDate = DateTime.Today;
            ins.SalesInvoice.PaidAmount += payAmt;
            ins.SalesInvoice.RemainingAmount = Math.Max(0, ins.SalesInvoice.RemainingAmount - payAmt);
            amountLeft -= payAmt;

            if (ins.RemainingAmount <= 0)
            {
                ins.Status = InstallmentStatus.Paid;
            }
            else
            {
                ins.Status = InstallmentStatus.PartiallyPaid;
            }
        }
        else
        {
            // FIFO Payment Order: Oldest due date first
            var installments = await _context.InstallmentSchedules
                .Include(i => i.SalesInvoice)
                .Where(i => i.SalesInvoice.CustomerId == request.CustomerId && i.Status != InstallmentStatus.Paid)
                .OrderBy(i => i.DueDate)
                .ToListAsync(cancellationToken);

            if (!installments.Any())
                throw new Exception("لا توجد أقساط مستحقة على هذا العميل.");

            foreach (var ins in installments)
            {
                if (amountLeft <= 0) break;

                var payAmt = Math.Min(amountLeft, ins.RemainingAmount);
                ins.PaidAmount += payAmt;
                ins.PaidDate = DateTime.Today;
                ins.SalesInvoice.PaidAmount += payAmt;
                ins.SalesInvoice.RemainingAmount = Math.Max(0, ins.SalesInvoice.RemainingAmount - payAmt);
                amountLeft -= payAmt;

                if (ins.RemainingAmount <= 0)
                {
                    ins.Status = InstallmentStatus.Paid;
                }
                else
                {
                    ins.Status = InstallmentStatus.PartiallyPaid;
                }
            }
        }

        // Apply ledger entry
        _context.CustomerLedgers.Add(new CustomerLedger
        {
            CustomerId = request.CustomerId,
            TransactionDate = DateTime.Today,
            TransactionType = "Payment",
            ReferenceNumber = request.Reference ?? "INST-COLL",
            ReferenceId = request.SpecificInstallmentId,
            Debit = 0m,
            Credit = request.Amount,
            RunningBalance = customer.Balance - request.Amount,
            Notes = request.Notes ?? "تحصيل أقسط مبيعات",
            CreatedAt = DateTime.UtcNow
        });

        // 3. Generate accounting entry (receipt entry)
        var jeNumber = await AccountingTreeHelper.GetNextJournalEntryNumberAsync(_context, cancellationToken);
        var fiscalPeriod = await AccountingTreeHelper.GetOpenFiscalPeriodAsync(_context, DateTime.Today, cancellationToken);

        var baseCurrency = await _context.Currencies.FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken)
            ?? throw new Exception("العملة الأساسية للنظام غير محددة.");

        var journalEntry = new JournalEntry
        {
            EntryNumber = jeNumber,
            EntryDate = DateTime.Today,
            Description = $"قيد تحصيل أقساط من العميل {customer.NameAr}",
            Reference = request.Reference ?? "INST-COLL",
            Status = JournalEntryStatus.Draft, // Draft
            FiscalPeriodId = fiscalPeriod.Id,
            CurrencyId = baseCurrency.Id,
            ExchangeRate = 1m,
            CreatedAt = DateTime.UtcNow
        };

        // Safe / Bank routing
        int paymentAccountId = 0;
        if (method.UseIntermediaryAccount && method.IntermediaryAccountId.HasValue)
        {
            paymentAccountId = method.IntermediaryAccountId.Value;
        }
        else if (method.AccountId.HasValue)
        {
            paymentAccountId = method.AccountId.Value;
        }
        else if (method.SafeId.HasValue)
        {
            var safe = await _context.Safes.AsNoTracking().FirstOrDefaultAsync(s => s.Id == method.SafeId.Value, cancellationToken);
            if (safe != null) paymentAccountId = safe.AccountId;
        }
        else if (method.BankId.HasValue)
        {
            var bank = await _context.Banks.AsNoTracking().FirstOrDefaultAsync(b => b.Id == method.BankId.Value, cancellationToken);
            if (bank != null) paymentAccountId = bank.AccountId;
        }

        if (paymentAccountId == 0)
        {
            var generalSafe = await _context.Safes.FirstOrDefaultAsync(s => s.IsActive, cancellationToken);
            if (generalSafe != null) paymentAccountId = generalSafe.AccountId;
            else throw new Exception("حساب الخزينة/البنك الافتراضي غير محدد.");
        }

        // Debit Safe/Bank
        journalEntry.Lines.Add(new JournalEntryLine
        {
            AccountId = paymentAccountId,
            DebitAmount = request.Amount,
            CreditAmount = 0m,
            BaseDebitAmount = request.Amount,
            BaseCreditAmount = 0m,
            Description = $"تحصيل قسط العميل {customer.NameAr}",
            LineOrder = 1
        });

        // Credit Customer Receivable
        var customerAccountId = customer.AccountId;
        if (customerAccountId == null || customerAccountId == 0)
        {
            var systemSettings = await _context.SystemSettings.ToDictionaryAsync(s => s.Key, s => s.Value, cancellationToken);
            var defaultCustAccStr = systemSettings.GetValueOrDefault("CustomerReceivableAccountId");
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
            Description = $"تحصيل قسط العميل {customer.NameAr}",
            LineOrder = 2
        });

        _context.JournalEntries.Add(journalEntry);
        customer.Balance -= request.Amount;

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
