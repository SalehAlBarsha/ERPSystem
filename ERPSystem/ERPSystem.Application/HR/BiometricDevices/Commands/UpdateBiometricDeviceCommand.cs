using ERPSystem.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.HR.BiometricDevices.Commands;

public class UpdateBiometricDeviceCommand : IRequest<bool>
{
    public int Id { get; set; }
    public string DeviceName { get; set; } = string.Empty;
    public string IpAddress { get; set; } = string.Empty;
    public int Port { get; set; } = 4370;
    public string? SerialNumber { get; set; }
    public string Location { get; set; } = string.Empty;
    public bool IsOnline { get; set; }
}

public class UpdateBiometricDeviceCommandHandler : IRequestHandler<UpdateBiometricDeviceCommand, bool>
{
    private readonly IERPDbContext _context;

    public UpdateBiometricDeviceCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(UpdateBiometricDeviceCommand request, CancellationToken cancellationToken)
    {
        var device = await _context.BiometricDevices
            .FirstOrDefaultAsync(d => d.Id == request.Id, cancellationToken);

        if (device == null)
        {
            throw new InvalidOperationException("جهاز البصمة غير موجود.");
        }

        var duplicateIp = await _context.BiometricDevices
            .AnyAsync(d => d.IpAddress == request.IpAddress && d.Id != request.Id, cancellationToken);

        if (duplicateIp)
        {
            throw new InvalidOperationException("يوجد جهاز آخر مسجل بنفس عنوان الـ IP.");
        }

        device.DeviceName = request.DeviceName;
        device.IpAddress = request.IpAddress;
        device.Port = request.Port;
        device.SerialNumber = request.SerialNumber;
        device.Location = request.Location;
        device.IsOnline = request.IsOnline;
        device.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
