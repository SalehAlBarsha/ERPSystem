using ERPSystem.Application.Accounting.Services;
using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Accounting.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.Safes;

public class SafeDto
{
    public int Id { get; set; }
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public int AccountId { get; set; }
    public string AccountCode { get; set; } = string.Empty;
    public string AccountNameAr { get; set; } = string.Empty;
    public decimal Balance { get; set; }
}

public class GetSafesQuery : IRequest<List<SafeDto>>
{
    public string? UserId { get; set; }
}

public class GetSafesQueryHandler : IRequestHandler<GetSafesQuery, List<SafeDto>>
{
    private readonly IERPDbContext _context;
    public GetSafesQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<SafeDto>> Handle(GetSafesQuery request, CancellationToken cancellationToken)
    {
        var query = _context.Safes.AsNoTracking().Include(s => s.Account).AsQueryable();

        if (!string.IsNullOrEmpty(request.UserId))
        {
            query = query.Where(s => _context.UserSafes.Any(us => us.SafeId == s.Id && us.UserId == request.UserId));
        }

        var safes = await query.OrderBy(s => s.NameAr).ToListAsync(cancellationToken);
        if (!safes.Any()) return new List<SafeDto>();

        var accountIds = safes.Select(s => s.AccountId).Distinct().ToList();
        var accounts = safes.Select(s => s.Account).Where(a => a != null).DistinctBy(a => a.Id).ToList();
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

        return safes.Select(s =>
        {
            var ob = openingMap.TryGetValue(s.AccountId, out var o) ? o : (0m, 0m);
            var tx = postedSums.TryGetValue(s.AccountId, out var t) ? (t.Debit, t.Credit) : (0m, 0m);
            decimal net = (ob.Item1 + tx.Item1) - (ob.Item2 + tx.Item2);
            decimal bal = s.Account?.AccountNature == AccountNature.Credit ? -net : net;

            return new SafeDto
            {
                Id = s.Id,
                NameAr = s.NameAr,
                NameEn = s.NameEn,
                IsActive = s.IsActive,
                AccountId = s.AccountId,
                AccountCode = s.Account?.AccountCode ?? string.Empty,
                AccountNameAr = s.Account?.AccountNameAr ?? string.Empty,
                Balance = bal
            };
        }).ToList();
    }
}

public class CreateSafeCommand : IRequest<int>
{
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public int AccountId { get; set; }
}

public class CreateSafeCommandHandler : IRequestHandler<CreateSafeCommand, int>
{
    private readonly IERPDbContext _context;
    public CreateSafeCommandHandler(IERPDbContext context) => _context = context;

    public async Task<int> Handle(CreateSafeCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.NameAr))
            throw new Exception("اسم الخزينة بالعربي مطلوب.");

        var account = await _context.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.AccountId, cancellationToken)
            ?? throw new Exception("الحساب المحاسبي المحدد غير موجود.");
        if (account.IsSummary || !account.IsActive)
            throw new Exception("يجب ربط الخزينة بحساب فرعي نشط غير تجميعي.");

        var safe = new Safe
        {
            NameAr = request.NameAr.Trim(),
            NameEn = request.NameEn?.Trim() ?? string.Empty,
            IsActive = request.IsActive,
            AccountId = request.AccountId,
            CreatedAt = DateTime.UtcNow
        };
        _context.Safes.Add(safe);
        await _context.SaveChangesAsync(cancellationToken);
        return safe.Id;
    }
}

public class UpdateSafeCommand : IRequest<bool>
{
    public int Id { get; set; }
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public int AccountId { get; set; }
}

public class UpdateSafeCommandHandler : IRequestHandler<UpdateSafeCommand, bool>
{
    private readonly IERPDbContext _context;
    public UpdateSafeCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(UpdateSafeCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.NameAr))
            throw new Exception("اسم الخزينة بالعربي مطلوب.");

        var safe = await _context.Safes.FindAsync(new object[] { request.Id }, cancellationToken)
            ?? throw new Exception("الخزينة غير موجودة.");

        var account = await _context.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.AccountId, cancellationToken)
            ?? throw new Exception("الحساب المحاسبي المحدد غير موجود.");
        if (account.IsSummary || !account.IsActive)
            throw new Exception("يجب ربط الخزينة بحساب فرعي نشط غير تجميعي.");

        safe.NameAr = request.NameAr.Trim();
        safe.NameEn = request.NameEn?.Trim() ?? string.Empty;
        safe.IsActive = request.IsActive;
        safe.AccountId = request.AccountId;
        safe.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}

public class DeleteSafeCommand : IRequest<bool>
{
    public int Id { get; set; }
}

public class DeleteSafeCommandHandler : IRequestHandler<DeleteSafeCommand, bool>
{
    private readonly IERPDbContext _context;
    public DeleteSafeCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(DeleteSafeCommand request, CancellationToken cancellationToken)
    {
        var safe = await _context.Safes.FindAsync(new object[] { request.Id }, cancellationToken)
            ?? throw new KeyNotFoundException("الخزينة غير موجودة.");

        if (await _context.Vouchers.AsNoTracking().AnyAsync(v => v.SafeId == request.Id, cancellationToken))
            throw new Exception("لا يمكن حذف الخزينة لوجود سندات مرتبطة بها. يمكنك تعطيلها بدلاً من الحذف.");

        if (await _context.PaymentMethods.AsNoTracking().AnyAsync(pm => pm.SafeId == request.Id, cancellationToken))
            throw new Exception("لا يمكن حذف الخزينة لارتباطها بطرق دفع.");

        if (await _context.PosConfigs.AsNoTracking().AnyAsync(pc => pc.SafeId == request.Id, cancellationToken))
            throw new Exception("لا يمكن حذف الخزينة لارتباطها بإعدادات نقاط البيع.");

        var userSafes = await _context.UserSafes.Where(us => us.SafeId == request.Id).ToListAsync(cancellationToken);
        if (userSafes.Any())
            _context.UserSafes.RemoveRange(userSafes);

        _context.Safes.Remove(safe);
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
