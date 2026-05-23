using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ERPSystem.Application.Identity.Users.Commands;

public class UpdateRecordUsersCommand : IRequest<bool>
{
    public string RecordType { get; set; } = string.Empty; // "Account", "Bank", "Safe", "Customer", "Vendor"
    public int RecordId { get; set; }
    public List<string> UserIds { get; set; } = new();
}

public class UpdateRecordUsersCommandHandler : IRequestHandler<UpdateRecordUsersCommand, bool>
{
    private readonly IERPDbContext _context;
    
    public UpdateRecordUsersCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(UpdateRecordUsersCommand request, CancellationToken cancellationToken)
    {
        switch (request.RecordType)
        {
            case "Account":
                var existingAcc = await _context.UserAccounts.Where(x => x.AccountId == request.RecordId).ToListAsync(cancellationToken);
                _context.UserAccounts.RemoveRange(existingAcc);
                foreach(var id in request.UserIds) _context.UserAccounts.Add(new UserAccount { AccountId = request.RecordId, UserId = id });
                break;
            case "Bank":
                var existingBank = await _context.UserBanks.Where(x => x.BankId == request.RecordId).ToListAsync(cancellationToken);
                _context.UserBanks.RemoveRange(existingBank);
                foreach(var id in request.UserIds) _context.UserBanks.Add(new UserBank { BankId = request.RecordId, UserId = id });
                break;
            case "Safe":
                var existingSafe = await _context.UserSafes.Where(x => x.SafeId == request.RecordId).ToListAsync(cancellationToken);
                _context.UserSafes.RemoveRange(existingSafe);
                foreach(var id in request.UserIds) _context.UserSafes.Add(new UserSafe { SafeId = request.RecordId, UserId = id });
                break;
            case "Customer":
                var existingCust = await _context.UserCustomers.Where(x => x.CustomerId == request.RecordId).ToListAsync(cancellationToken);
                _context.UserCustomers.RemoveRange(existingCust);
                foreach(var id in request.UserIds) _context.UserCustomers.Add(new UserCustomer { CustomerId = request.RecordId, UserId = id });
                break;
            case "Vendor":
                var existingVend = await _context.UserVendors.Where(x => x.VendorId == request.RecordId).ToListAsync(cancellationToken);
                _context.UserVendors.RemoveRange(existingVend);
                foreach(var id in request.UserIds) _context.UserVendors.Add(new UserVendor { VendorId = request.RecordId, UserId = id });
                break;
            default:
                return false;
        }

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
