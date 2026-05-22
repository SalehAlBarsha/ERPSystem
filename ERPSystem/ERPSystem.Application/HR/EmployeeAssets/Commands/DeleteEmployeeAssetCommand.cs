using ERPSystem.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.HR.EmployeeAssets.Commands;

public class DeleteEmployeeAssetCommand : IRequest<bool>
{
    public int Id { get; set; }
}

public class DeleteEmployeeAssetCommandHandler : IRequestHandler<DeleteEmployeeAssetCommand, bool>
{
    private readonly IERPDbContext _context;

    public DeleteEmployeeAssetCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(DeleteEmployeeAssetCommand request, CancellationToken cancellationToken)
    {
        var asset = await _context.EmployeeAssets
            .FirstOrDefaultAsync(a => a.Id == request.Id, cancellationToken);

        if (asset == null) return false;

        _context.EmployeeAssets.Remove(asset);
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
