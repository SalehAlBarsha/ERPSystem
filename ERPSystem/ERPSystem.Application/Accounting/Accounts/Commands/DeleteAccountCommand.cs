using ERPSystem.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.Accounts.Commands;

public class DeleteAccountCommand : IRequest<bool>
{
    public int Id { get; set; }
}

public class DeleteAccountCommandHandler : IRequestHandler<DeleteAccountCommand, bool>
{
    private readonly IERPDbContext _context;

    public DeleteAccountCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(DeleteAccountCommand request, CancellationToken cancellationToken)
    {
        var account = await _context.Accounts.FindAsync(new object[] { request.Id }, cancellationToken);
        if (account == null)
            throw new Exception("الحساب غير موجود.");

        // Prevent deleting accounts that have children
        var hasChildren = await _context.Accounts.AnyAsync(a => a.ParentAccountId == request.Id, cancellationToken);
        if (hasChildren)
            throw new Exception("لا يمكن حذف هذا الحساب لأنه يحتوي على حسابات فرعية. قم بحذف الحسابات الفرعية أولاً.");

        // Prevent deleting accounts that have journal entries
        var hasEntries = await _context.JournalEntryLines.AnyAsync(j => j.AccountId == request.Id, cancellationToken);
        if (hasEntries)
            throw new Exception("لا يمكن حذف هذا الحساب لأنه مرتبط بقيود محاسبية.");

        _context.Accounts.Remove(account);
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
