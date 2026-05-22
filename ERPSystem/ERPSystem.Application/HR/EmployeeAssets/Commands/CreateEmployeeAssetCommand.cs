using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.HR.Entities;
using MediatR;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.HR.EmployeeAssets.Commands;

public class CreateEmployeeAssetCommand : IRequest<int>
{
    public int EmployeeId { get; set; }
    public string AssetName { get; set; } = string.Empty;
    public string? SerialNumber { get; set; }
    public DateTime HandoverDate { get; set; }
    public DateTime? ReturnDate { get; set; }
    public string Status { get; set; } = "Active";
    public string? Notes { get; set; }
}

public class CreateEmployeeAssetCommandHandler : IRequestHandler<CreateEmployeeAssetCommand, int>
{
    private readonly IERPDbContext _context;

    public CreateEmployeeAssetCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<int> Handle(CreateEmployeeAssetCommand request, CancellationToken cancellationToken)
    {
        var asset = new EmployeeAsset
        {
            EmployeeId = request.EmployeeId,
            AssetName = request.AssetName,
            SerialNumber = request.SerialNumber,
            HandoverDate = request.HandoverDate.Date,
            ReturnDate = request.ReturnDate?.Date,
            Status = request.Status,
            Notes = request.Notes,
            CreatedAt = DateTime.UtcNow
        };

        _context.EmployeeAssets.Add(asset);
        await _context.SaveChangesAsync(cancellationToken);

        return asset.Id;
    }
}
