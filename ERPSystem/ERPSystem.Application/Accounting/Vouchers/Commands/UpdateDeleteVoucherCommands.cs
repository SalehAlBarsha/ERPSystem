using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.Vouchers.Commands;

public class UpdateVoucherLineCommand
{
    public int AccountId { get; set; }
    public int? CustomerId { get; set; }
    public int? VendorId { get; set; }
    public int? CostCenterId { get; set; }
    public decimal Amount { get; set; }
    public string Description { get; set; } = string.Empty;
}

public class UpdateVoucherCommand : IRequest<bool>
{
    public int Id { get; set; }
    public DateTime VoucherDate { get; set; }
    public decimal TotalAmount { get; set; }
    public string Description { get; set; } = string.Empty;
    public string Reference { get; set; } = string.Empty;
    
    public PaymentMethod PaymentMethod { get; set; }
    public int AccountId { get; set; } 
    public int? SafeId { get; set; }
    public int? BankId { get; set; }
    
    public string? CheckNumber { get; set; }
    public DateTime? CheckDate { get; set; }
    public string? CheckBankName { get; set; }
    public bool PostEntry { get; set; }

    public List<UpdateVoucherLineCommand> Lines { get; set; } = new();
}

public class UpdateVoucherCommandHandler : IRequestHandler<UpdateVoucherCommand, bool>
{
    private readonly IERPDbContext _context;

    public UpdateVoucherCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(UpdateVoucherCommand request, CancellationToken cancellationToken)
    {
        var voucher = await _context.Vouchers
            .Include(v => v.Lines)
            .Include(v => v.JournalEntry)
                .ThenInclude(je => je.Lines)
            .FirstOrDefaultAsync(v => v.Id == request.Id, cancellationToken);

        if (voucher == null)
            throw new Exception("السند غير موجود");

        var settings = await _context.AccountingSettings.FirstOrDefaultAsync(cancellationToken);
        bool allowEdit = settings?.AllowEditPostedEntries ?? false;

        if (voucher.JournalEntry?.Status == JournalEntryStatus.Posted && !allowEdit)
            throw new Exception("لا يمكن تعديل السند لأن القيد المحاسبي المرتبط به مرحّل. الرجاء إلغاء ترحيل القيد أولاً أو تفعيل خيار تعديل القيود المرحلة من الإعدادات.");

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

        // Get fiscal period containing voucher date and verify it is open
        var activeFiscalPeriod = await _context.FiscalPeriods
            .Include(p => p.FiscalYear)
            .FirstOrDefaultAsync(p => p.StartDate <= request.VoucherDate && p.EndDate >= request.VoucherDate, cancellationToken);
        if (activeFiscalPeriod == null)
            throw new Exception($"لا توجد فترة مالية تغطي التاريخ {request.VoucherDate:yyyy/MM/dd}.");

        if (activeFiscalPeriod.IsClosed || activeFiscalPeriod.FiscalYear.IsClosed)
            throw new Exception("الفترة المالية أو السنة المالية للفترة المحددة مغلقة. لا يمكن حفظ التعديلات.");

        // 1. Update Voucher
        voucher.VoucherDate = request.VoucherDate;
        voucher.TotalAmount = request.TotalAmount;
        voucher.Description = request.Description;
        voucher.Reference = request.Reference;
        voucher.PaymentMethod = request.PaymentMethod;
        voucher.AccountId = request.AccountId;
        voucher.SafeId = request.SafeId;
        voucher.BankId = request.BankId;
        voucher.CheckNumber = request.CheckNumber;
        voucher.CheckDate = request.CheckDate;
        voucher.CheckBankName = request.CheckBankName;
        voucher.UpdatedAt = DateTime.UtcNow;

        // Replace Voucher Lines
        _context.VoucherLines.RemoveRange(voucher.Lines);
        voucher.Lines = request.Lines.Select(l => new VoucherLine
        {
            AccountId = l.AccountId,
            CustomerId = l.CustomerId,
            VendorId = l.VendorId,
            CostCenterId = l.CostCenterId,
            Amount = l.Amount,
            Description = string.IsNullOrWhiteSpace(l.Description) ? request.Description : l.Description
        }).ToList();

        // 2. Update Journal Entry if exists
        if (voucher.JournalEntry != null)
        {
            voucher.JournalEntry.EntryDate = request.VoucherDate;
            voucher.JournalEntry.Description = request.Description;
            voucher.JournalEntry.FiscalPeriodId = activeFiscalPeriod.Id;
            voucher.JournalEntry.UpdatedAt = DateTime.UtcNow;
            if (request.PostEntry)
            {
                voucher.JournalEntry.Status = JournalEntryStatus.Posted;
                voucher.JournalEntry.PostedAt = DateTime.UtcNow;
                voucher.JournalEntry.PostedBy = "Admin";
            }

            // Remove existing lines and recreate them
            _context.JournalEntryLines.RemoveRange(voucher.JournalEntry.Lines);

            int lineOrder = 1;
            if (voucher.VoucherType == VoucherType.Receipt)
            {
                voucher.JournalEntry.Lines.Add(new JournalEntryLine { 
                    JournalEntryId = voucher.JournalEntry.Id, AccountId = request.AccountId, 
                    DebitAmount = request.TotalAmount, CreditAmount = 0, 
                    BaseDebitAmount = request.TotalAmount, BaseCreditAmount = 0, 
                    Description = request.Description, LineOrder = lineOrder++ 
                });
                
                foreach(var line in request.Lines)
                {
                    voucher.JournalEntry.Lines.Add(new JournalEntryLine { 
                        JournalEntryId = voucher.JournalEntry.Id, AccountId = line.AccountId, 
                        DebitAmount = 0, CreditAmount = line.Amount, 
                        BaseDebitAmount = 0, BaseCreditAmount = line.Amount, 
                        Description = line.Description, CostCenterId = line.CostCenterId,
                        CustomerId = line.CustomerId, VendorId = line.VendorId, LineOrder = lineOrder++ 
                    });
                }
            }
            else
            {
                voucher.JournalEntry.Lines.Add(new JournalEntryLine { 
                    JournalEntryId = voucher.JournalEntry.Id, AccountId = request.AccountId, 
                    DebitAmount = 0, CreditAmount = request.TotalAmount, 
                    BaseDebitAmount = 0, BaseCreditAmount = request.TotalAmount, 
                    Description = request.Description, LineOrder = lineOrder++ 
                });
                
                foreach(var line in request.Lines)
                {
                    voucher.JournalEntry.Lines.Add(new JournalEntryLine { 
                        JournalEntryId = voucher.JournalEntry.Id, AccountId = line.AccountId, 
                        DebitAmount = line.Amount, CreditAmount = 0, 
                        BaseDebitAmount = line.Amount, BaseCreditAmount = 0, 
                        Description = line.Description, CostCenterId = line.CostCenterId,
                        CustomerId = line.CustomerId, VendorId = line.VendorId, LineOrder = lineOrder++ 
                    });
                }
            }
        }

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}

// === DELETE VOUCHER COMMAND ===
public class DeleteVoucherCommand : IRequest<bool>
{
    public int Id { get; set; }
}

public class DeleteVoucherCommandHandler : IRequestHandler<DeleteVoucherCommand, bool>
{
    private readonly IERPDbContext _context;

    public DeleteVoucherCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(DeleteVoucherCommand request, CancellationToken cancellationToken)
    {
        var voucher = await _context.Vouchers
            .Include(v => v.Lines)
            .Include(v => v.JournalEntry)
                .ThenInclude(je => je.Lines)
            .FirstOrDefaultAsync(v => v.Id == request.Id, cancellationToken);

        if (voucher == null)
            throw new Exception("السند غير موجود");

        var settings = await _context.AccountingSettings.FirstOrDefaultAsync(cancellationToken);
        bool allowEdit = settings?.AllowEditPostedEntries ?? false;

        if (voucher.JournalEntry?.Status == JournalEntryStatus.Posted && !allowEdit)
            throw new Exception("لا يمكن حذف السند لأن القيد المحاسبي المرتبط به مرحّل. الرجاء إلغاء ترحيل القيد أولاً أو تفعيل خيار تعديل القيود المرحلة من الإعدادات.");

        // Check if period is closed
        if (voucher.JournalEntry != null)
        {
            var fiscalPeriod = await _context.FiscalPeriods
                .Include(p => p.FiscalYear)
                .FirstOrDefaultAsync(p => p.Id == voucher.JournalEntry.FiscalPeriodId, cancellationToken);
            if (fiscalPeriod != null && (fiscalPeriod.IsClosed || fiscalPeriod.FiscalYear.IsClosed))
                throw new Exception("لا يمكن حذف السند في فترة مالية أو سنة مالية مغلقة.");
        }

        if (voucher.JournalEntry != null)
        {
            _context.JournalEntryLines.RemoveRange(voucher.JournalEntry.Lines);
            _context.JournalEntries.Remove(voucher.JournalEntry);
        }

        _context.VoucherLines.RemoveRange(voucher.Lines);
        _context.Vouchers.Remove(voucher);
        
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
