using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.Vouchers.Commands;

public class CreateVoucherLineCommand
{
    public int AccountId { get; set; }
    public int? CustomerId { get; set; }
    public int? VendorId { get; set; }
    public int? CostCenterId { get; set; }
    public decimal Amount { get; set; }
    public string Description { get; set; } = string.Empty;
}

public class CreateVoucherCommand : IRequest<int>
{
    public VoucherType VoucherType { get; set; }
    public DateTime VoucherDate { get; set; }
    public decimal TotalAmount { get; set; }
    public string Description { get; set; } = string.Empty;
    public string Reference { get; set; } = string.Empty;
    
    public PaymentMethod PaymentMethod { get; set; }
    public int AccountId { get; set; } // The header account (Safe, Bank, etc)
    public int? SafeId { get; set; }
    public int? BankId { get; set; }
    
    public string? CheckNumber { get; set; }
    public DateTime? CheckDate { get; set; }
    public string? CheckBankName { get; set; }
    public bool PostEntry { get; set; }

    public List<CreateVoucherLineCommand> Lines { get; set; } = new();
}

public class CreateVoucherCommandHandler : IRequestHandler<CreateVoucherCommand, int>
{
    private readonly IERPDbContext _context;

    public CreateVoucherCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<int> Handle(CreateVoucherCommand request, CancellationToken cancellationToken)
    {
        // Validation
        if (request.Lines == null || !request.Lines.Any())
            throw new Exception("يجب إضافة سطر واحد على الأقل للسند.");
            
        var sumLines = request.Lines.Sum(l => l.Amount);
        if (sumLines != request.TotalAmount)
            throw new Exception("مجموع المبالغ في الأسطر لا يساوي إجمالي مبلغ السند.");

        // 1. Determine Voucher Number
        var prefix = request.VoucherType == VoucherType.Receipt ? "RV-" : "PV-";
        var count = await _context.Vouchers.CountAsync(v => v.VoucherType == request.VoucherType, cancellationToken);
        var voucherNumber = $"{prefix}{DateTime.Now:yyyyMMdd}-{(count + 1):D4}";

        // 2. Create Journal Entry
        var baseCurrency = await _context.Currencies.FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken);
        if (baseCurrency == null)
            throw new Exception("لا توجد عملة أساسية معرفة في النظام. يرجى تعريف العملة الأساسية أولاً.");
            
        var currencyId = baseCurrency.Id;
        
        var activeFiscalPeriod = await _context.FiscalPeriods.FirstOrDefaultAsync(cancellationToken);
        if (activeFiscalPeriod == null)
            throw new Exception("لا توجد فترة مالية معرفة في النظام. يرجى تعريف فترة مالية أولاً للحفظ.");
        
        // حساب أرقام تسلسل القيود (لضمان تسلسل موحد لجميع القيود في النظام)
        var lastEntry = await _context.JournalEntries
            .Where(j => j.EntryNumber.StartsWith("JE-"))
            .OrderByDescending(j => j.EntryNumber)
            .FirstOrDefaultAsync(cancellationToken);
        int nextNum = 1;
        if (lastEntry != null)
        {
            // استخراج الجزء الرقمي الأخير (يدعم كلا التنسيقين JE-000001 و JE-20260606-0001)
            var parts = lastEntry.EntryNumber.Split('-');
            if (parts.Length > 0 && int.TryParse(parts[^1], out int parsed))
            {
                nextNum = parsed + 1;
            }
        }
        
        var journalEntry = new JournalEntry
        {
            EntryNumber = $"JE-{nextNum:D6}",
            EntryDate = request.VoucherDate,
            Description = request.Description,
            Status = request.PostEntry ? JournalEntryStatus.Posted : JournalEntryStatus.Draft,
            PostedAt = request.PostEntry ? DateTime.UtcNow : null,
            PostedBy = request.PostEntry ? "Admin" : null,
            CreatedAt = DateTime.UtcNow,
            CurrencyId = currencyId,
            FiscalPeriodId = activeFiscalPeriod.Id,
            ExchangeRate = 1,
            Lines = new List<JournalEntryLine>()
        };

        // 3. Create Journal Entry Lines
        int lineOrder = 1;
        
        if (request.VoucherType == VoucherType.Receipt)
        {
            // Receipt: Debit the Header Account (Safe/Bank)
            journalEntry.Lines.Add(new JournalEntryLine { 
                AccountId = request.AccountId, 
                DebitAmount = request.TotalAmount, CreditAmount = 0, 
                BaseDebitAmount = request.TotalAmount, BaseCreditAmount = 0, 
                Description = request.Description, 
                LineOrder = lineOrder++ 
            });
            
            // Credit all lines
            foreach(var line in request.Lines)
            {
                journalEntry.Lines.Add(new JournalEntryLine { 
                    AccountId = line.AccountId, 
                    DebitAmount = 0, CreditAmount = line.Amount, 
                    BaseDebitAmount = 0, BaseCreditAmount = line.Amount, 
                    Description = line.Description, 
                    CostCenterId = line.CostCenterId, 
                    CustomerId = line.CustomerId,
                    VendorId = line.VendorId,
                    LineOrder = lineOrder++ 
                });
            }
        }
        else
        {
            // Payment: Credit the Header Account (Safe/Bank)
            journalEntry.Lines.Add(new JournalEntryLine { 
                AccountId = request.AccountId, 
                DebitAmount = 0, CreditAmount = request.TotalAmount, 
                BaseDebitAmount = 0, BaseCreditAmount = request.TotalAmount, 
                Description = request.Description, 
                LineOrder = lineOrder++ 
            });
            
            // Debit all lines
            foreach(var line in request.Lines)
            {
                journalEntry.Lines.Add(new JournalEntryLine { 
                    AccountId = line.AccountId, 
                    DebitAmount = line.Amount, CreditAmount = 0, 
                    BaseDebitAmount = line.Amount, BaseCreditAmount = 0, 
                    Description = line.Description, 
                    CostCenterId = line.CostCenterId, 
                    CustomerId = line.CustomerId,
                    VendorId = line.VendorId,
                    LineOrder = lineOrder++ 
                });
            }
        }

        // 4. Create Voucher
        var voucher = new Voucher
        {
            VoucherNumber = voucherNumber,
            VoucherType = request.VoucherType,
            VoucherDate = request.VoucherDate,
            TotalAmount = request.TotalAmount,
            Description = request.Description,
            Reference = request.Reference,
            PaymentMethod = request.PaymentMethod,
            AccountId = request.AccountId,
            SafeId = request.SafeId,
            BankId = request.BankId,
            CheckNumber = request.CheckNumber,
            CheckDate = request.CheckDate,
            CheckBankName = request.CheckBankName,
            JournalEntry = journalEntry,
            CreatedAt = DateTime.UtcNow,
            Lines = request.Lines.Select(l => new VoucherLine
            {
                AccountId = l.AccountId,
                CustomerId = l.CustomerId,
                VendorId = l.VendorId,
                CostCenterId = l.CostCenterId,
                Amount = l.Amount,
                Description = string.IsNullOrWhiteSpace(l.Description) ? request.Description : l.Description
            }).ToList()
        };

        _context.Vouchers.Add(voucher);
        await _context.SaveChangesAsync(cancellationToken);

        return voucher.Id;
    }
}
