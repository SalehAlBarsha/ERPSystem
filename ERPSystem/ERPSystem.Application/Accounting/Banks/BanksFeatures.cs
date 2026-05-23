using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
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
        var query = _context.Banks.Include(b => b.Account).AsQueryable();

        if (!string.IsNullOrEmpty(request.UserId))
        {
            query = query.Where(b => _context.UserBanks.Any(ub => ub.BankId == b.Id && ub.UserId == request.UserId));
        }

        return await query
            .Select(b => new BankDto
            {
                Id = b.Id,
                NameAr = b.NameAr,
                NameEn = b.NameEn,
                AccountNumber = b.AccountNumber,
                IsActive = b.IsActive,
                AccountId = b.AccountId,
                AccountCode = b.Account.AccountCode,
                AccountNameAr = b.Account.AccountNameAr
            }).ToListAsync(cancellationToken);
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
        var bank = new Bank
        {
            NameAr = request.NameAr,
            NameEn = request.NameEn,
            AccountNumber = request.AccountNumber,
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
        var bank = await _context.Banks.FindAsync(new object[] { request.Id }, cancellationToken);
        if (bank == null) throw new Exception("البنك غير موجود");

        bank.NameAr = request.NameAr;
        bank.NameEn = request.NameEn;
        bank.AccountNumber = request.AccountNumber;
        bank.IsActive = request.IsActive;
        bank.AccountId = request.AccountId;
        bank.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
