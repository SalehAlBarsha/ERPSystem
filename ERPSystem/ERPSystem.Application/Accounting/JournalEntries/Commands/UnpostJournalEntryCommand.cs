using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.JournalEntries.Commands;

public class UnpostJournalEntryCommand : IRequest<bool>
{
    public int Id { get; set; }
}

public class UnpostJournalEntryCommandHandler : IRequestHandler<UnpostJournalEntryCommand, bool>
{
    private readonly IERPDbContext _context;

    public UnpostJournalEntryCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(UnpostJournalEntryCommand request, CancellationToken cancellationToken)
    {
        var entry = await _context.JournalEntries
            .FirstOrDefaultAsync(j => j.Id == request.Id, cancellationToken);

        if (entry == null)
            throw new Exception("القيد غير موجود.");

        if (entry.Status != JournalEntryStatus.Posted)
            throw new Exception("القيد ليس مرحلاً لتتمكن من استرجاعه.");

        entry.Status = JournalEntryStatus.Draft;
        entry.PostedAt = null;
        entry.PostedBy = null;

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
