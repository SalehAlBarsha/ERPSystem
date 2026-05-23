using ERPSystem.Application.Accounting.Accounts.DTOs;
using ERPSystem.Application.Common.Interfaces;
using Mapster;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.Accounts.Queries;

public class GetAccountsQuery : IRequest<List<AccountDto>>
{
    public string? UserId { get; set; }
}

public class GetAccountsQueryHandler : IRequestHandler<GetAccountsQuery, List<AccountDto>>
{
    private readonly IERPDbContext _context;

    public GetAccountsQueryHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<List<AccountDto>> Handle(GetAccountsQuery request, CancellationToken cancellationToken)
    {
        var query = _context.Accounts.AsNoTracking().AsQueryable();

        if (!string.IsNullOrEmpty(request.UserId))
        {
            query = query.Where(a => _context.UserAccounts.Any(ua => ua.AccountId == a.Id && ua.UserId == request.UserId));
        }

        var accounts = await query
            .OrderBy(a => a.AccountCode)
            .ProjectToType<AccountDto>()
            .ToListAsync(cancellationToken);

        return accounts;
    }
}
