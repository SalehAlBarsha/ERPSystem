using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.Accounts.Commands;

public class UpdateAccountCommand : IRequest<bool>
{
    public int Id { get; set; }
    public string AccountNameAr { get; set; } = string.Empty;
    public string AccountNameEn { get; set; } = string.Empty;
    public AccountType AccountType { get; set; }
    public AccountNature AccountNature { get; set; }
    public bool IsSummary { get; set; }
    public decimal OpeningBalance { get; set; }
}

public class UpdateAccountCommandHandler : IRequestHandler<UpdateAccountCommand, bool>
{
    private readonly IERPDbContext _context;

    public UpdateAccountCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(UpdateAccountCommand request, CancellationToken cancellationToken)
    {
        var account = await _context.Accounts.FindAsync(new object[] { request.Id }, cancellationToken);
        if (account == null)
            throw new Exception("الحساب غير موجود.");

        // Don't allow changing IsSummary to false if it has children
        if (!request.IsSummary)
        {
            var hasChildren = await _context.Accounts.AnyAsync(a => a.ParentAccountId == request.Id, cancellationToken);
            if (hasChildren)
                throw new Exception("لا يمكن إلغاء صفة التجميع لأن هذا الحساب لديه حسابات فرعية.");
        }

        account.AccountNameAr = request.AccountNameAr;
        account.AccountNameEn = request.AccountNameEn;
        account.AccountType = request.AccountType;
        account.AccountNature = request.AccountNature;
        account.IsSummary = request.IsSummary;
        account.OpeningBalance = request.OpeningBalance;

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
