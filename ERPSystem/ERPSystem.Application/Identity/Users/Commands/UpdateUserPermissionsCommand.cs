using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Identity.Users.Commands;

public class UpdateUserPermissionsCommand : IRequest<bool>
{
    public string UserId { get; set; } = string.Empty;
    public List<int> AccountIds { get; set; } = new();
    public List<int> BankIds { get; set; } = new();
    public List<int> SafeIds { get; set; } = new();
    public List<int> CustomerIds { get; set; } = new();
    public List<int> VendorIds { get; set; } = new();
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
        var existingCustomers = await _context.UserCustomers.Where(x => x.UserId == request.UserId).ToListAsync(cancellationToken);
        _context.UserCustomers.RemoveRange(existingCustomers);
        foreach (var id in request.CustomerIds) _context.UserCustomers.Add(new UserCustomer { UserId = request.UserId, CustomerId = id });

        // Vendors
        var existingVendors = await _context.UserVendors.Where(x => x.UserId == request.UserId).ToListAsync(cancellationToken);
        _context.UserVendors.RemoveRange(existingVendors);
        foreach (var id in request.VendorIds) _context.UserVendors.Add(new UserVendor { UserId = request.UserId, VendorId = id });

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
