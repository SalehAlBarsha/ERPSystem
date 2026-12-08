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
    public bool IsActive { get; set; } = true;
    public decimal OpeningBalance { get; set; }
    public CashFlowCategory CashFlowCategory { get; set; } = CashFlowCategory.Auto;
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
        if (string.IsNullOrWhiteSpace(request.AccountNameAr))
            throw new Exception("اسم الحساب بالعربية مطلوب.");

        if (!Enum.IsDefined(typeof(AccountType), request.AccountType))
            throw new Exception("نوع الحساب غير صالح.");

        if (!Enum.IsDefined(typeof(AccountNature), request.AccountNature))
            throw new Exception("طبيعة الحساب غير صالحة.");

        var account = await _context.Accounts.FindAsync(new object[] { request.Id }, cancellationToken);
        if (account == null)
            throw new Exception("الحساب غير موجود.");

        bool hasChildren = await _context.Accounts.AnyAsync(a => a.ParentAccountId == request.Id, cancellationToken);
        bool hasEntries = await _context.JournalEntryLines.AnyAsync(l => l.AccountId == request.Id, cancellationToken);

        if (!request.IsSummary && hasChildren)
            throw new Exception("لا يمكن إلغاء صفة التجميع لأن هذا الحساب لديه حسابات فرعية.");

        if (request.IsSummary && !account.IsSummary && hasEntries)
            throw new Exception("لا يمكن تحويل الحساب إلى تجميعي لوجود قيود محاسبية مسجلة عليه.");

        if (request.IsSummary && request.OpeningBalance != 0)
            throw new Exception("لا يمكن تعيين رصيد افتتاحي لحساب تجميعي.");

        if ((account.AccountType != request.AccountType || account.AccountNature != request.AccountNature) && hasEntries)
            throw new Exception("لا يمكن تغيير نوع أو طبيعة الحساب بعد وجود قيود محاسبية مسجلة عليه.");

        if (!request.IsActive && account.IsActive)
        {
            bool hasActiveChildren = await _context.Accounts.AnyAsync(a => a.ParentAccountId == request.Id && a.IsActive, cancellationToken);
            if (hasActiveChildren)
                throw new Exception("لا يمكن تعطيل الحساب لوجود حسابات فرعية نشطة تحته.");
        }

        account.AccountNameAr = request.AccountNameAr.Trim();
        account.AccountNameEn = request.AccountNameEn?.Trim() ?? string.Empty;
        account.AccountType = request.AccountType;
        account.AccountNature = request.AccountNature;
        account.IsSummary = request.IsSummary;
        account.IsActive = request.IsActive;
        account.OpeningBalance = request.IsSummary ? 0m : request.OpeningBalance;
        account.CashFlowCategory = Enum.IsDefined(typeof(CashFlowCategory), request.CashFlowCategory) ? request.CashFlowCategory : CashFlowCategory.Auto;
        account.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
