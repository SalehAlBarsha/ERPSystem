using ERPSystem.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Identity.Users.Queries;

public class UserPermissionsDto
{
    public string UserId { get; set; } = string.Empty;
    public List<int> AccountIds { get; set; } = new();
    public List<int> BankIds { get; set; } = new();
    public List<int> SafeIds { get; set; } = new();
    public List<int> CustomerCategoryIds { get; set; } = new();
    public List<int> VendorCategoryIds { get; set; } = new();
    public List<int> WarehouseIds { get; set; } = new();
}

public class GetUserPermissionsQuery : IRequest<UserPermissionsDto>
{
    public string UserId { get; set; } = string.Empty;
}

public class GetUserPermissionsQueryHandler : IRequestHandler<GetUserPermissionsQuery, UserPermissionsDto>
{
    private readonly IERPDbContext _context;
    
    public GetUserPermissionsQueryHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<UserPermissionsDto> Handle(GetUserPermissionsQuery request, CancellationToken cancellationToken)
    {
        var dto = new UserPermissionsDto { UserId = request.UserId };
        
        dto.AccountIds = await _context.UserAccounts.Where(x => x.UserId == request.UserId).Select(x => x.AccountId).ToListAsync(cancellationToken);
        dto.BankIds = await _context.UserBanks.Where(x => x.UserId == request.UserId).Select(x => x.BankId).ToListAsync(cancellationToken);
        dto.SafeIds = await _context.UserSafes.Where(x => x.UserId == request.UserId).Select(x => x.SafeId).ToListAsync(cancellationToken);
        dto.CustomerCategoryIds = await _context.UserCustomerCategories.Where(x => x.UserId == request.UserId).Select(x => x.CustomerCategoryId).ToListAsync(cancellationToken);
        dto.VendorCategoryIds = await _context.UserVendorCategories.Where(x => x.UserId == request.UserId).Select(x => x.VendorCategoryId).ToListAsync(cancellationToken);
        dto.WarehouseIds = await _context.UserWarehouses.Where(x => x.UserId == request.UserId).Select(x => x.WarehouseId).ToListAsync(cancellationToken);

        return dto;
    }
}
