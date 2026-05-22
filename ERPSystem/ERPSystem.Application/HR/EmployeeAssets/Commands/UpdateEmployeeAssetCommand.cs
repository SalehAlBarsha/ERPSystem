using ERPSystem.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.HR.EmployeeAssets.Commands;

public class UpdateEmployeeAssetCommand : IRequest<bool>
{
    public int Id { get; set; }
    public string AssetName { get; set; } = string.Empty;
    public string? SerialNumber { get; set; }
    public DateTime HandoverDate { get; set; }
    public DateTime? ReturnDate { get; set; }
    public string Status { get; set; } = "Active";
    public string? Notes { get; set; }
}

public class UpdateEmployeeAssetCommandHandler : IRequestHandler<UpdateEmployeeAssetCommand, bool>
{
    private readonly IERPDbContext _context;

    public UpdateEmployeeAssetCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(UpdateEmployeeAssetCommand request, CancellationToken cancellationToken)
    {
        var asset = await _context.EmployeeAssets
            .FirstOrDefaultAsync(a => a.Id == request.Id, cancellationToken);

        if (asset == null) return false;

        asset.AssetName = request.AssetName;
        asset.SerialNumber = request.SerialNumber;
        asset.HandoverDate = request.HandoverDate.Date;
        asset.ReturnDate = request.ReturnDate?.Date;
        asset.Status = request.Status;
        asset.Notes = request.Notes;
        asset.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
