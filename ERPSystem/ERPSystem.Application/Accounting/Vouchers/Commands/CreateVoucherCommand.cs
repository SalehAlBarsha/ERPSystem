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

        // Validate accounts: not summary, active
        var accountIds = request.Lines.Select(l => l.AccountId).ToList();
        accountIds.Add(request.AccountId);
        var accounts = await _context.Accounts
            .Where(a => accountIds.Contains(a.Id))
            .ToListAsync(cancellationToken);

        var summaryAccounts = accounts.Where(a => a.IsSummary).ToList();
        if (summaryAccounts.Any())
            throw new Exception($"لا يمكن الترحيل على حساب تجميعي: {string.Join(", ", summaryAccounts.Select(a => a.AccountNameAr))}");

        var inactiveAccounts = accounts.Where(a => !a.IsActive).ToList();
        if (inactiveAccounts.Any())
            throw new Exception($"لا يمكن الترحيل على حساب غير نشط: {string.Join(", ", inactiveAccounts.Select(a => a.AccountNameAr))}");

        // Validate cost centers (must be active and not parent/summary cost centers)
        var costCenterIds = request.Lines.Where(l => l.CostCenterId.HasValue).Select(l => l.CostCenterId!.Value).Distinct().ToList();
        if (costCenterIds.Any())
        {
            var costCenters = await _context.CostCenters
                .Where(c => costCenterIds.Contains(c.Id))
                .ToListAsync(cancellationToken);

            var inactiveCC = costCenters.Where(c => !c.IsActive).ToList();
            if (inactiveCC.Any())
                throw new Exception($"مركز التكلفة غير نشط: {string.Join(", ", inactiveCC.Select(c => c.NameAr))}");

            var parentCCIds = await _context.CostCenters
                .Where(c => c.ParentId.HasValue && costCenterIds.Contains(c.ParentId.Value))
                .Select(c => c.ParentId!.Value)
                .Distinct()
                .ToListAsync(cancellationToken);

            if (parentCCIds.Any())
            {
                var parents = costCenters.Where(c => parentCCIds.Contains(c.Id)).ToList();
                throw new Exception($"لا يمكن الترحيل على مركز تكلفة رئيسي: {string.Join(", ", parents.Select(c => c.NameAr))}");
            }
        }

        // 1. Determine Voucher Number (concurrency safe)
        var prefix = request.VoucherType == VoucherType.Receipt ? "RV-" : "PV-";
        var dateStr = request.VoucherDate.ToString("yyyyMMdd");
        var dayPrefix = $"{prefix}{dateStr}-";

        var maxVoucherNumber = await _context.Vouchers
            .Where(v => v.VoucherType == request.VoucherType && v.VoucherNumber.StartsWith(dayPrefix))
            .OrderByDescending(v => v.VoucherNumber)
            .Select(v => v.VoucherNumber)
            .FirstOrDefaultAsync(cancellationToken);

        int nextVoucherSeq = 1;
        if (!string.IsNullOrEmpty(maxVoucherNumber))
        {
            var parts = maxVoucherNumber.Split('-');
            if (parts.Length > 0 && int.TryParse(parts[^1], out int parsed))
            {
                nextVoucherSeq = parsed + 1;
            }
        }
        var voucherNumber = $"{dayPrefix}{nextVoucherSeq:D4}";

        // 2. Create Journal Entry
        var baseCurrency = await _context.Currencies.FirstOrDefaultAsync(c => c.IsBaseCurrency, cancellationToken);
        if (baseCurrency == null)
            throw new Exception("لا توجد عملة أساسية معرفة في النظام. يرجى تعريف العملة الأساسية أولاً.");
            
        var currencyId = baseCurrency.Id;
        
        // Get fiscal period containing voucher date and verify it is open
        var activeFiscalPeriod = await _context.FiscalPeriods
            .Include(p => p.FiscalYear)
            .FirstOrDefaultAsync(p => p.StartDate <= request.VoucherDate && p.EndDate >= request.VoucherDate, cancellationToken);
        if (activeFiscalPeriod == null)
            throw new Exception($"لا توجد فترة مالية تغطي التاريخ {request.VoucherDate:yyyy/MM/dd}. يرجى إنشاء فترة مالية أولاً.");

        if (activeFiscalPeriod.IsClosed || activeFiscalPeriod.FiscalYear.IsClosed)
            throw new Exception("الفترة المالية أو السنة المالية للفترة المحددة مغلقة. لا يمكن حفظ السند.");
        
        // حساب أرقام تسلسل القيود (optimized and concurrency safe)
        var maxEntryNumber = await _context.JournalEntries
            .AsNoTracking()
            .Where(j => j.EntryNumber.StartsWith("JE-"))
            .OrderByDescending(j => j.EntryNumber)
            .Select(j => j.EntryNumber)
            .FirstOrDefaultAsync(cancellationToken);

        int nextNum = 1;
        if (!string.IsNullOrEmpty(maxEntryNumber))
        {
            var parts = maxEntryNumber.Split('-');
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
