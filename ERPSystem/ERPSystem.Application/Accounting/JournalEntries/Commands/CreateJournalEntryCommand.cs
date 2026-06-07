using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.JournalEntries.Commands;

public class CreateJournalEntryCommand : IRequest<int>
{
    public DateTime EntryDate { get; set; } = DateTime.Today;
    public string Description { get; set; } = string.Empty;
    public string? Reference { get; set; }
    public int CurrencyId { get; set; }
    public decimal ExchangeRate { get; set; } = 1m;
    public List<JournalEntryLineInput> Lines { get; set; } = new();
}

public class JournalEntryLineInput
{
    public int AccountId { get; set; }
    public decimal DebitAmount { get; set; }
    public decimal CreditAmount { get; set; }
    public string? Description { get; set; }
    public int? CostCenterId { get; set; }
    public int? CustomerId { get; set; }
    public int? VendorId { get; set; }
}

public class CreateJournalEntryCommandHandler : IRequestHandler<CreateJournalEntryCommand, int>
{
    private readonly IERPDbContext _context;

    public CreateJournalEntryCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<int> Handle(CreateJournalEntryCommand request, CancellationToken cancellationToken)
    {
        // Validate: at least 2 lines
        if (request.Lines.Count < 2)
            throw new Exception("القيد يجب أن يحتوي على سطرين على الأقل.");

        // Validate: debit = credit (balanced entry)
        var totalDebit = request.Lines.Sum(l => l.DebitAmount);
        var totalCredit = request.Lines.Sum(l => l.CreditAmount);
        if (totalDebit != totalCredit)
            throw new Exception($"القيد غير متوازن. إجمالي المدين ({totalDebit:N2}) لا يساوي إجمالي الدائن ({totalCredit:N2}).");

        if (totalDebit == 0)
            throw new Exception("إجمالي القيد يجب أن يكون أكبر من صفر.");

        // Validate: each line has either debit or credit (not both, not zero)
        foreach (var line in request.Lines)
        {
            if (line.DebitAmount > 0 && line.CreditAmount > 0)
                throw new Exception("كل سطر يجب أن يكون إما مدين أو دائن وليس الاثنين معاً.");
            if (line.DebitAmount == 0 && line.CreditAmount == 0)
                throw new Exception("كل سطر يجب أن يحتوي على مبلغ مدين أو دائن.");
        }

        // Validate: no posting to summary accounts
        var accountIds = request.Lines.Select(l => l.AccountId).Distinct().ToList();
        var accounts = await _context.Accounts
            .Where(a => accountIds.Contains(a.Id))
            .ToListAsync(cancellationToken);

        var summaryAccounts = accounts.Where(a => a.IsSummary).ToList();
        if (summaryAccounts.Any())
            throw new Exception($"لا يمكن الترحيل على حساب تجميعي: {string.Join(", ", summaryAccounts.Select(a => a.AccountNameAr))}");

        // Generate entry number (لضمان تسلسل موحد لجميع القيود في النظام)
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

        // Get default fiscal period and currency
        var fiscalPeriod = await _context.FiscalPeriods.FirstOrDefaultAsync(cancellationToken);
        
        var currencyId = request.CurrencyId;
        var exchangeRate = request.ExchangeRate;
        if (currencyId == 0)
        {
            var baseCurr = await _context.Currencies.FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken);
            if (baseCurr == null) throw new Exception("لا توجد عملة أساسية. يرجى إضافة عملة من الإعدادات.");
            currencyId = baseCurr.Id;
            exchangeRate = baseCurr.ExchangeRate;
        }

        if (fiscalPeriod == null)
            throw new Exception("لا توجد فترة مالية. يرجى إنشاء سنة مالية أولاً من الإعدادات.");

        var entry = new JournalEntry
        {
            EntryNumber = $"JE-{nextNum:D6}",
            EntryDate = request.EntryDate,
            Description = request.Description,
            Reference = request.Reference,
            Status = JournalEntryStatus.Draft,
            FiscalPeriodId = fiscalPeriod.Id,
            CurrencyId = currencyId,
            ExchangeRate = exchangeRate,
            CreatedAt = DateTime.UtcNow,
            Lines = request.Lines.Select((l, index) => new JournalEntryLine
            {
                AccountId = l.AccountId,
                DebitAmount = l.DebitAmount,
                CreditAmount = l.CreditAmount,
                BaseDebitAmount = l.DebitAmount * exchangeRate,
                BaseCreditAmount = l.CreditAmount * exchangeRate,
                Description = l.Description,
                LineOrder = index + 1,
                CostCenterId = l.CostCenterId,
                CustomerId = l.CustomerId,
                VendorId = l.VendorId
            }).ToList()
        };

        _context.JournalEntries.Add(entry);
        await _context.SaveChangesAsync(cancellationToken);

        return entry.Id;
    }
}
