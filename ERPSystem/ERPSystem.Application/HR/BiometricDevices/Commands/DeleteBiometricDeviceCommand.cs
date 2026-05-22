using ERPSystem.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.HR.BiometricDevices.Commands;

public class DeleteBiometricDeviceCommand : IRequest<bool>
{
    public int Id { get; set; }
}

public class DeleteBiometricDeviceCommandHandler : IRequestHandler<DeleteBiometricDeviceCommand, bool>
{
    private readonly IERPDbContext _context;

    public DeleteBiometricDeviceCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(DeleteBiometricDeviceCommand request, CancellationToken cancellationToken)
    {
        var device = await _context.BiometricDevices
            .FirstOrDefaultAsync(d => d.Id == request.Id, cancellationToken);

        if (device == null)
        {
            throw new InvalidOperationException("جهاز البصمة غير موجود.");
        }

        _context.BiometricDevices.Remove(device);
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
