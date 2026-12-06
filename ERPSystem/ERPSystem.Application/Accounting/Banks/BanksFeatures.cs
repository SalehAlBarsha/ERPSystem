using ERPSystem.Application.Accounting.Services;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.Banks;

public class BankDto
{
    public int Id { get; set; }
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string AccountNumber { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public int AccountId { get; set; }
    public string AccountCode { get; set; } = string.Empty;
    public string AccountNameAr { get; set; } = string.Empty;
    public decimal Balance { get; set; }
}

public class GetBanksQuery : IRequest<List<BankDto>>
{
    public string? UserId { get; set; }
}

public class GetBanksQueryHandler : IRequestHandler<GetBanksQuery, List<BankDto>>
{
    private readonly IERPDbContext _context;
    public GetBanksQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<BankDto>> Handle(GetBanksQuery request, CancellationToken cancellationToken)
    {
        var query = _context.Banks.AsNoTracking().Include(b => b.Account).AsQueryable();

        if (!string.IsNullOrEmpty(request.UserId))
        {
            query = query.Where(b => _context.UserBanks.Any(ub => ub.BankId == b.Id && ub.UserId == request.UserId));
        }

        var banks = await query.OrderBy(b => b.NameAr).ToListAsync(cancellationToken);
        if (!banks.Any()) return new List<BankDto>();

        var accountIds = banks.Select(b => b.AccountId).Distinct().ToList();
        var accounts = banks.Select(b => b.Account).Where(a => a != null).DistinctBy(a => a.Id).ToList();
        var openingMap = await AccountingTreeHelper.GetOpeningBalancesByAccountAsync(_context, accounts, DateTime.Today, null, cancellationToken);

        var postedSums = await _context.JournalEntryLines
            .AsNoTracking()
            .Where(l => l.JournalEntry.Status == JournalEntryStatus.Posted && accountIds.Contains(l.AccountId))
            .GroupBy(l => l.AccountId)
            .Select(g => new
            {
                AccountId = g.Key,
                Debit = g.Sum(x => x.BaseDebitAmount != 0 ? x.BaseDebitAmount : x.DebitAmount),
                Credit = g.Sum(x => x.BaseCreditAmount != 0 ? x.BaseCreditAmount : x.CreditAmount)
            })
            .ToDictionaryAsync(x => x.AccountId, cancellationToken);

        return banks.Select(b =>
        {
            var ob = openingMap.TryGetValue(b.AccountId, out var o) ? o : (0m, 0m);
            var tx = postedSums.TryGetValue(b.AccountId, out var t) ? (t.Debit, t.Credit) : (0m, 0m);
            decimal net = (ob.Item1 + tx.Item1) - (ob.Item2 + tx.Item2);
            decimal bal = b.Account?.AccountNature == AccountNature.Credit ? -net : net;

            return new BankDto
            {
                Id = b.Id,
                NameAr = b.NameAr,
                NameEn = b.NameEn,
                AccountNumber = b.AccountNumber,
                IsActive = b.IsActive,
                AccountId = b.AccountId,
                AccountCode = b.Account?.AccountCode ?? string.Empty,
                AccountNameAr = b.Account?.AccountNameAr ?? string.Empty,
                Balance = bal
            };
        }).ToList();
    }
}

public class CreateBankCommand : IRequest<int>
{
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string AccountNumber { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public int AccountId { get; set; }
}

public class CreateBankCommandHandler : IRequestHandler<CreateBankCommand, int>
{
    private readonly IERPDbContext _context;
    public CreateBankCommandHandler(IERPDbContext context) => _context = context;

    public async Task<int> Handle(CreateBankCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.NameAr))
            throw new Exception("اسم البنك بالعربي مطلوب.");
        if (string.IsNullOrWhiteSpace(request.AccountNumber))
            throw new Exception("رقم الحساب البنكي مطلوب.");

        var account = await _context.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.AccountId, cancellationToken)
            ?? throw new Exception("الحساب المحاسبي المحدد غير موجود.");
        if (account.IsSummary || !account.IsActive)
            throw new Exception("يجب ربط البنك بحساب فرعي نشط غير تجميعي.");

        var bank = new Bank
        {
            NameAr = request.NameAr.Trim(),
            NameEn = request.NameEn?.Trim() ?? string.Empty,
            AccountNumber = request.AccountNumber.Trim(),
            IsActive = request.IsActive,
            AccountId = request.AccountId,
            CreatedAt = DateTime.UtcNow
        };
        _context.Banks.Add(bank);
        await _context.SaveChangesAsync(cancellationToken);
        return bank.Id;
    }
}

public class UpdateBankCommand : IRequest<bool>
{
    public int Id { get; set; }
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string AccountNumber { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public int AccountId { get; set; }
}

public class UpdateBankCommandHandler : IRequestHandler<UpdateBankCommand, bool>
{
    private readonly IERPDbContext _context;
    public UpdateBankCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(UpdateBankCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.NameAr))
            throw new Exception("اسم البنك بالعربي مطلوب.");
        if (string.IsNullOrWhiteSpace(request.AccountNumber))
            throw new Exception("رقم الحساب البنكي مطلوب.");

        var bank = await _context.Banks.FindAsync(new object[] { request.Id }, cancellationToken)
            ?? throw new Exception("البنك غير موجود.");

        var account = await _context.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.AccountId, cancellationToken)
            ?? throw new Exception("الحساب المحاسبي المحدد غير موجود.");
        if (account.IsSummary || !account.IsActive)
            throw new Exception("يجب ربط البنك بحساب فرعي نشط غير تجميعي.");

        bank.NameAr = request.NameAr.Trim();
        bank.NameEn = request.NameEn?.Trim() ?? string.Empty;
        bank.AccountNumber = request.AccountNumber.Trim();
        bank.IsActive = request.IsActive;
        bank.AccountId = request.AccountId;
        bank.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}

public class DeleteBankCommand : IRequest<bool>
{
    public int Id { get; set; }
}

public class DeleteBankCommandHandler : IRequestHandler<DeleteBankCommand, bool>
{
    private readonly IERPDbContext _context;
    public DeleteBankCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(DeleteBankCommand request, CancellationToken cancellationToken)
    {
        var bank = await _context.Banks.FindAsync(new object[] { request.Id }, cancellationToken)
            ?? throw new KeyNotFoundException("البنك غير موجود.");

        if (await _context.Vouchers.AsNoTracking().AnyAsync(v => v.BankId == request.Id, cancellationToken))
            throw new Exception("لا يمكن حذف البنك لوجود سندات مرتبطة به. يمكنك تعطيله بدلاً من الحذف.");

        if (await _context.PaymentMethods.AsNoTracking().AnyAsync(pm => pm.BankId == request.Id, cancellationToken))
            throw new Exception("لا يمكن حذف البنك لارتباطه بطرق دفع.");

        var userBanks = await _context.UserBanks.Where(ub => ub.BankId == request.Id).ToListAsync(cancellationToken);
        if (userBanks.Any())
            _context.UserBanks.RemoveRange(userBanks);

        _context.Banks.Remove(bank);
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
