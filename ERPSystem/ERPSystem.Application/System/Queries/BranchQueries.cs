using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.System.DTOs;
using ERPSystem.Application.System.Services;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.System.Queries;

public class GetBranchesQuery : IRequest<List<BranchDto>>
{
    public bool OnlyActive { get; set; } = true;
    public int? UserId { get; set; }
}

public class GetBranchesQueryHandler : IRequestHandler<GetBranchesQuery, List<BranchDto>>
{
    private readonly IERPDbContext _context;
    public GetBranchesQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<BranchDto>> Handle(GetBranchesQuery request, CancellationToken cancellationToken)
    {
        var query = _context.Branches.AsNoTracking();

        if (request.OnlyActive)
        {
            query = query.Where(b => b.IsActive);
        }

        var allowedBranchIds = await BranchAccessHelper.GetAllowedBranchIdsAsync(_context, request.UserId, cancellationToken);
        if (allowedBranchIds != null)
        {
            query = query.Where(b => allowedBranchIds.Contains(b.Id));
        }

        var branches = await query.ToListAsync(cancellationToken);
        var dtos = new List<BranchDto>();

        foreach (var b in branches)
        {
            var costCenterName = b.CostCenterId.HasValue ? await _context.CostCenters.Where(cc => cc.Id == b.CostCenterId).Select(cc => cc.NameAr).FirstOrDefaultAsync(cancellationToken) : null;
            var defaultWarehouseName = b.DefaultWarehouseId.HasValue ? await _context.Warehouses.Where(w => w.Id == b.DefaultWarehouseId).Select(w => w.NameAr).FirstOrDefaultAsync(cancellationToken) : null;
            var revAccName = await _context.Accounts.Where(a => a.Id == b.RevenueAccountId).Select(a => a.AccountNameAr).FirstOrDefaultAsync(cancellationToken);
            var cogsAccName = await _context.Accounts.Where(a => a.Id == b.CostOfGoodsAccountId).Select(a => a.AccountNameAr).FirstOrDefaultAsync(cancellationToken);
            var invAccName = await _context.Accounts.Where(a => a.Id == b.InventoryAccountId).Select(a => a.AccountNameAr).FirstOrDefaultAsync(cancellationToken);
            var taxAccName = b.TaxAccountId.HasValue ? await _context.Accounts.Where(a => a.Id == b.TaxAccountId).Select(a => a.AccountNameAr).FirstOrDefaultAsync(cancellationToken) : null;
            var discAccName = b.DiscountAccountId.HasValue ? await _context.Accounts.Where(a => a.Id == b.DiscountAccountId).Select(a => a.AccountNameAr).FirstOrDefaultAsync(cancellationToken) : null;
            var recAccName = b.CustomerReceivableAccountId.HasValue ? await _context.Accounts.Where(a => a.Id == b.CustomerReceivableAccountId).Select(a => a.AccountNameAr).FirstOrDefaultAsync(cancellationToken) : null;

            dtos.Add(new BranchDto
            {
                Id = b.Id,
                Code = b.Code,
                NameAr = b.NameAr,
                NameEn = b.NameEn,
                IsActive = b.IsActive,
                CostCenterId = b.CostCenterId,
                CostCenterName = costCenterName,
                DefaultWarehouseId = b.DefaultWarehouseId,
                DefaultWarehouseName = defaultWarehouseName,
                RevenueAccountId = b.RevenueAccountId,
                RevenueAccountName = revAccName ?? string.Empty,
                CostOfGoodsAccountId = b.CostOfGoodsAccountId,
                CostOfGoodsAccountName = cogsAccName ?? string.Empty,
                InventoryAccountId = b.InventoryAccountId,
                InventoryAccountName = invAccName ?? string.Empty,
                TaxAccountId = b.TaxAccountId,
                TaxAccountName = taxAccName,
                DiscountAccountId = b.DiscountAccountId,
                DiscountAccountName = discAccName,
                CustomerReceivableAccountId = b.CustomerReceivableAccountId,
                CustomerReceivableAccountName = recAccName
            });
        }

        return dtos;
    }
}

public class GetBranchByIdQuery : IRequest<BranchDto?>
{
    public int Id { get; set; }
    public int? UserId { get; set; }
}

public class GetBranchByIdQueryHandler : IRequestHandler<GetBranchByIdQuery, BranchDto?>
{
    private readonly IERPDbContext _context;
    public GetBranchByIdQueryHandler(IERPDbContext context) => _context = context;

    public async Task<BranchDto?> Handle(GetBranchByIdQuery request, CancellationToken cancellationToken)
    {
        if (!await BranchAccessHelper.HasBranchAccessAsync(_context, request.UserId, request.Id, cancellationToken))
            return null;

        var b = await _context.Branches.AsNoTracking().FirstOrDefaultAsync(x => x.Id == request.Id, cancellationToken);
        if (b == null) return null;

        var costCenterName = b.CostCenterId.HasValue ? await _context.CostCenters.Where(cc => cc.Id == b.CostCenterId).Select(cc => cc.NameAr).FirstOrDefaultAsync(cancellationToken) : null;
        var defaultWarehouseName = b.DefaultWarehouseId.HasValue ? await _context.Warehouses.Where(w => w.Id == b.DefaultWarehouseId).Select(w => w.NameAr).FirstOrDefaultAsync(cancellationToken) : null;
        var revAccName = await _context.Accounts.Where(a => a.Id == b.RevenueAccountId).Select(a => a.AccountNameAr).FirstOrDefaultAsync(cancellationToken);
        var cogsAccName = await _context.Accounts.Where(a => a.Id == b.CostOfGoodsAccountId).Select(a => a.AccountNameAr).FirstOrDefaultAsync(cancellationToken);
        var invAccName = await _context.Accounts.Where(a => a.Id == b.InventoryAccountId).Select(a => a.AccountNameAr).FirstOrDefaultAsync(cancellationToken);
        var taxAccName = b.TaxAccountId.HasValue ? await _context.Accounts.Where(a => a.Id == b.TaxAccountId).Select(a => a.AccountNameAr).FirstOrDefaultAsync(cancellationToken) : null;
        var discAccName = b.DiscountAccountId.HasValue ? await _context.Accounts.Where(a => a.Id == b.DiscountAccountId).Select(a => a.AccountNameAr).FirstOrDefaultAsync(cancellationToken) : null;
        var recAccName = b.CustomerReceivableAccountId.HasValue ? await _context.Accounts.Where(a => a.Id == b.CustomerReceivableAccountId).Select(a => a.AccountNameAr).FirstOrDefaultAsync(cancellationToken) : null;

        return new BranchDto
        {
            Id = b.Id,
            Code = b.Code,
            NameAr = b.NameAr,
            NameEn = b.NameEn,
            IsActive = b.IsActive,
            CostCenterId = b.CostCenterId,
            CostCenterName = costCenterName,
            DefaultWarehouseId = b.DefaultWarehouseId,
            DefaultWarehouseName = defaultWarehouseName,
            RevenueAccountId = b.RevenueAccountId,
            RevenueAccountName = revAccName ?? string.Empty,
            CostOfGoodsAccountId = b.CostOfGoodsAccountId,
            CostOfGoodsAccountName = cogsAccName ?? string.Empty,
            InventoryAccountId = b.InventoryAccountId,
            InventoryAccountName = invAccName ?? string.Empty,
            TaxAccountId = b.TaxAccountId,
            TaxAccountName = taxAccName,
            DiscountAccountId = b.DiscountAccountId,
            DiscountAccountName = discAccName,
            CustomerReceivableAccountId = b.CustomerReceivableAccountId,
            CustomerReceivableAccountName = recAccName
        };
    }
}
