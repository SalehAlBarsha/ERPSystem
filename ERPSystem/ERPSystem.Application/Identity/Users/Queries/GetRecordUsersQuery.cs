using ERPSystem.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Identity.Users.Queries;

public class GetRecordUsersQuery : IRequest<List<string>>
{
    public string RecordType { get; set; } = string.Empty; // "Account", "Bank", "Safe", "CustomerCategory", "VendorCategory"
    public int RecordId { get; set; }
}

public class GetRecordUsersQueryHandler : IRequestHandler<GetRecordUsersQuery, List<string>>
{
    private readonly IERPDbContext _context;
    
    public GetRecordUsersQueryHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<List<string>> Handle(GetRecordUsersQuery request, CancellationToken cancellationToken)
    {
        return request.RecordType switch
        {
            "Account" => await _context.UserAccounts.Where(x => x.AccountId == request.RecordId).Select(x => x.UserId).ToListAsync(cancellationToken),
            "Bank" => await _context.UserBanks.Where(x => x.BankId == request.RecordId).Select(x => x.UserId).ToListAsync(cancellationToken),
            "Safe" => await _context.UserSafes.Where(x => x.SafeId == request.RecordId).Select(x => x.UserId).ToListAsync(cancellationToken),
            "CustomerCategory" => await _context.UserCustomerCategories.Where(x => x.CustomerCategoryId == request.RecordId).Select(x => x.UserId).ToListAsync(cancellationToken),
            "VendorCategory" => await _context.UserVendorCategories.Where(x => x.VendorCategoryId == request.RecordId).Select(x => x.UserId).ToListAsync(cancellationToken),
            _ => new List<string>()
        };
    }
}
