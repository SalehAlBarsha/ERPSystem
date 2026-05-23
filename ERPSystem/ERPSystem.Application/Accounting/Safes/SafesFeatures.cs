using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Accounting.Entities;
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
        var query = _context.Safes.Include(s => s.Account).AsQueryable();

        if (!string.IsNullOrEmpty(request.UserId))
        {
            query = query.Where(s => _context.UserSafes.Any(us => us.SafeId == s.Id && us.UserId == request.UserId));
        }

        return await query
            .Select(s => new SafeDto
            {
                Id = s.Id,
                NameAr = s.NameAr,
                NameEn = s.NameEn,
                IsActive = s.IsActive,
                AccountId = s.AccountId,
                AccountCode = s.Account.AccountCode,
                AccountNameAr = s.Account.AccountNameAr
            }).ToListAsync(cancellationToken);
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
        var safe = new Safe
        {
            NameAr = request.NameAr,
            NameEn = request.NameEn,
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
        var safe = await _context.Safes.FindAsync(new object[] { request.Id }, cancellationToken);
        if (safe == null) throw new Exception("الخزينة غير موجودة");

        safe.NameAr = request.NameAr;
        safe.NameEn = request.NameEn;
        safe.IsActive = request.IsActive;
        safe.AccountId = request.AccountId;
        safe.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
