using ERPSystem.Application.Accounting.Accounts.DTOs;
using ERPSystem.Application.Common.Interfaces;
using Mapster;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Accounting.Accounts.Queries;

public class GetAccountsQuery : IRequest<List<AccountDto>>
{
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
        var accounts = await _context.Accounts
            .OrderBy(a => a.AccountCode)
            .AsNoTracking()
            .ProjectToType<AccountDto>()
            .ToListAsync(cancellationToken);

        return accounts;
    }
}
