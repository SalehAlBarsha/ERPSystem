using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using ERPSystem.Domain.Identity.Entities;
using ERPSystem.Domain.Inventory.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Identity.Users.Commands;

public class UpdateUserPermissionsCommand : IRequest<bool>
{
    public string UserId { get; set; } = string.Empty;
    public List<int> AccountIds { get; set; } = new();
    public List<int> BankIds { get; set; } = new();
    public List<int> SafeIds { get; set; } = new();
    public List<int> CustomerCategoryIds { get; set; } = new();
    public List<int> VendorCategoryIds { get; set; } = new();
    public List<int> WarehouseIds { get; set; } = new();
    public List<int> BranchIds { get; set; } = new();
}

public class UpdateUserPermissionsCommandHandler : IRequestHandler<UpdateUserPermissionsCommand, bool>
{
    private readonly IERPDbContext _context;
    
    public UpdateUserPermissionsCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(UpdateUserPermissionsCommand request, CancellationToken cancellationToken)
    {
        // Accounts
        var existingAccounts = await _context.UserAccounts.Where(x => x.UserId == request.UserId).ToListAsync(cancellationToken);
        _context.UserAccounts.RemoveRange(existingAccounts);
        foreach (var id in request.AccountIds) _context.UserAccounts.Add(new UserAccount { UserId = request.UserId, AccountId = id });

        // Banks
        var existingBanks = await _context.UserBanks.Where(x => x.UserId == request.UserId).ToListAsync(cancellationToken);
        _context.UserBanks.RemoveRange(existingBanks);
        foreach (var id in request.BankIds) _context.UserBanks.Add(new UserBank { UserId = request.UserId, BankId = id });

        // Safes
        var existingSafes = await _context.UserSafes.Where(x => x.UserId == request.UserId).ToListAsync(cancellationToken);
        _context.UserSafes.RemoveRange(existingSafes);
        foreach (var id in request.SafeIds) _context.UserSafes.Add(new UserSafe { UserId = request.UserId, SafeId = id });

        // Customers
        var existingCustomers = await _context.UserCustomerCategories.Where(x => x.UserId == request.UserId).ToListAsync(cancellationToken);
        _context.UserCustomerCategories.RemoveRange(existingCustomers);
        foreach (var id in request.CustomerCategoryIds) _context.UserCustomerCategories.Add(new UserCustomerCategory { UserId = request.UserId, CustomerCategoryId = id });

        // Vendors
        var existingVendors = await _context.UserVendorCategories.Where(x => x.UserId == request.UserId).ToListAsync(cancellationToken);
        _context.UserVendorCategories.RemoveRange(existingVendors);
        foreach (var id in request.VendorCategoryIds) _context.UserVendorCategories.Add(new UserVendorCategory { UserId = request.UserId, VendorCategoryId = id });

        // Warehouses
        var existingWarehouses = await _context.UserWarehouses.Where(x => x.UserId == request.UserId).ToListAsync(cancellationToken);
        _context.UserWarehouses.RemoveRange(existingWarehouses);
        foreach (var id in request.WarehouseIds.Distinct()) _context.UserWarehouses.Add(new UserWarehouse { UserId = request.UserId, WarehouseId = id });

        // Branches
        if (int.TryParse(request.UserId, out int intUserId))
        {
            var existingBranches = await _context.UserBranches.Where(x => x.UserId == intUserId).ToListAsync(cancellationToken);
            _context.UserBranches.RemoveRange(existingBranches);
            foreach (var id in request.BranchIds.Distinct()) _context.UserBranches.Add(new UserBranch { UserId = intUserId, BranchId = id });
        }

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
