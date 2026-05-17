using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.JournalEntries.Commands;

public class PostJournalEntryCommand : IRequest<bool>
{
    public int Id { get; set; }
}

public class PostJournalEntryCommandHandler : IRequestHandler<PostJournalEntryCommand, bool>
{
    private readonly IERPDbContext _context;

    public PostJournalEntryCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(PostJournalEntryCommand request, CancellationToken cancellationToken)
    {
        var entry = await _context.JournalEntries
            .Include(j => j.Lines)
            .FirstOrDefaultAsync(j => j.Id == request.Id, cancellationToken);

        if (entry == null)
            throw new Exception("القيد غير موجود.");

        if (entry.Status == JournalEntryStatus.Posted)
            throw new Exception("القيد مرحّل بالفعل.");

        if (entry.Status == JournalEntryStatus.Voided)
            throw new Exception("لا يمكن ترحيل قيد ملغي.");

        // Re-validate balance
        var totalDebit = entry.Lines.Sum(l => l.DebitAmount);
        var totalCredit = entry.Lines.Sum(l => l.CreditAmount);
        if (totalDebit != totalCredit)
            throw new Exception("القيد غير متوازن. لا يمكن الترحيل.");

        entry.Status = JournalEntryStatus.Posted;
        entry.PostedAt = DateTime.UtcNow;
        entry.PostedBy = "Admin";

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
