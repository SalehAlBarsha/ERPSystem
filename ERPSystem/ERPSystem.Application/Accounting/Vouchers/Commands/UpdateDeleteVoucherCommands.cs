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

        if (voucher.JournalEntry?.Status == JournalEntryStatus.Posted)
            throw new Exception("لا يمكن تعديل السند لأن القيد المحاسبي المرتبط به مرحّل. الرجاء إلغاء ترحيل القيد أولاً.");

        if (request.Lines == null || !request.Lines.Any())
            throw new Exception("يجب إضافة سطر واحد على الأقل للسند.");
            
        var sumLines = request.Lines.Sum(l => l.Amount);
        if (sumLines != request.TotalAmount)
            throw new Exception("مجموع المبالغ في الأسطر لا يساوي إجمالي مبلغ السند.");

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

        if (voucher.JournalEntry?.Status == JournalEntryStatus.Posted)
            throw new Exception("لا يمكن حذف السند لأن القيد المحاسبي المرتبط به مرحّل.");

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
