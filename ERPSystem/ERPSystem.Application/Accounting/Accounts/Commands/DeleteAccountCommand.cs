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

        if (await _context.Vouchers.AnyAsync(v => v.AccountId == request.Id, cancellationToken) ||
            await _context.VoucherLines.AnyAsync(vl => vl.AccountId == request.Id, cancellationToken))
            throw new Exception("لا يمكن حذف هذا الحساب لارتباطه بسندات قبض أو صرف.");

        if (await _context.Safes.AnyAsync(s => s.AccountId == request.Id, cancellationToken) ||
            await _context.Banks.AnyAsync(b => b.AccountId == request.Id, cancellationToken) ||
            await _context.Customers.AnyAsync(c => c.AccountId == request.Id, cancellationToken) ||
            await _context.Vendors.AnyAsync(v => v.AccountId == request.Id, cancellationToken) ||
            await _context.PaymentMethods.AnyAsync(p => p.AccountId == request.Id || p.IntermediaryAccountId == request.Id, cancellationToken) ||
            await _context.FiscalYearOpeningBalances.AnyAsync(ob => ob.AccountId == request.Id, cancellationToken))
            throw new Exception("لا يمكن حذف هذا الحساب لارتباطه ببيانات أساسية أو أرصدة افتتاحية.");

        _context.Accounts.Remove(account);
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
