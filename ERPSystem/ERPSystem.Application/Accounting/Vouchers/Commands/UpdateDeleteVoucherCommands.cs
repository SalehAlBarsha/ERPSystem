using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.Vouchers.Commands;

// === UPDATE VOUCHER COMMAND ===
public class UpdateVoucherCommand : IRequest<bool>
{
    public int Id { get; set; }
    public DateTime VoucherDate { get; set; }
    public decimal Amount { get; set; }
    public int AccountId { get; set; } 
    public int RelatedAccountId { get; set; } 
    public int? CostCenterId { get; set; }
    public string Description { get; set; } = string.Empty;
    public string Reference { get; set; } = string.Empty;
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
            .Include(v => v.JournalEntry)
                .ThenInclude(je => je.Lines)
            .FirstOrDefaultAsync(v => v.Id == request.Id, cancellationToken);

        if (voucher == null)
            throw new Exception("السند غير موجود");

        if (voucher.JournalEntry?.Status == JournalEntryStatus.Posted)
            throw new Exception("لا يمكن تعديل السند لأن القيد المحاسبي المرتبط به مرحّل. الرجاء إلغاء ترحيل القيد أولاً.");

        // 1. Update Voucher
        voucher.VoucherDate = request.VoucherDate;
        voucher.Amount = request.Amount;
        voucher.AccountId = request.AccountId;
        voucher.RelatedAccountId = request.RelatedAccountId;
        voucher.CostCenterId = request.CostCenterId;
        voucher.Description = request.Description;
        voucher.Reference = request.Reference;
        voucher.UpdatedAt = DateTime.UtcNow;

        // 2. Update Journal Entry if exists
        if (voucher.JournalEntry != null)
        {
            voucher.JournalEntry.EntryDate = request.VoucherDate;
            voucher.JournalEntry.Description = request.Description;
            voucher.JournalEntry.UpdatedAt = DateTime.UtcNow;

            // Remove existing lines and recreate them
            _context.JournalEntryLines.RemoveRange(voucher.JournalEntry.Lines);

            if (voucher.VoucherType == VoucherType.Receipt)
            {
                voucher.JournalEntry.Lines.Add(new Domain.Accounting.Entities.JournalEntryLine { JournalEntryId = voucher.JournalEntry.Id, AccountId = request.AccountId, DebitAmount = request.Amount, CreditAmount = 0, BaseDebitAmount = request.Amount, BaseCreditAmount = 0, Description = request.Description, LineOrder = 1 });
                voucher.JournalEntry.Lines.Add(new Domain.Accounting.Entities.JournalEntryLine { JournalEntryId = voucher.JournalEntry.Id, AccountId = request.RelatedAccountId, DebitAmount = 0, CreditAmount = request.Amount, BaseDebitAmount = 0, BaseCreditAmount = request.Amount, Description = request.Description, CostCenterId = request.CostCenterId, LineOrder = 2 });
            }
            else
            {
                voucher.JournalEntry.Lines.Add(new Domain.Accounting.Entities.JournalEntryLine { JournalEntryId = voucher.JournalEntry.Id, AccountId = request.RelatedAccountId, DebitAmount = request.Amount, CreditAmount = 0, BaseDebitAmount = request.Amount, BaseCreditAmount = 0, Description = request.Description, CostCenterId = request.CostCenterId, LineOrder = 1 });
                voucher.JournalEntry.Lines.Add(new Domain.Accounting.Entities.JournalEntryLine { JournalEntryId = voucher.JournalEntry.Id, AccountId = request.AccountId, DebitAmount = 0, CreditAmount = request.Amount, BaseDebitAmount = 0, BaseCreditAmount = request.Amount, Description = request.Description, LineOrder = 2 });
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

        _context.Vouchers.Remove(voucher);
        
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
