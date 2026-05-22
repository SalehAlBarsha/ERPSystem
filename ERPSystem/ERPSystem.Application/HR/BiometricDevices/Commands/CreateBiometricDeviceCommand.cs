using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.HR.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.HR.BiometricDevices.Commands;

public class CreateBiometricDeviceCommand : IRequest<int>
{
    public string DeviceName { get; set; } = string.Empty;
    public string IpAddress { get; set; } = string.Empty;
    public int Port { get; set; } = 4370;
    public string? SerialNumber { get; set; }
    public string Location { get; set; } = string.Empty;
}

public class CreateBiometricDeviceCommandHandler : IRequestHandler<CreateBiometricDeviceCommand, int>
{
    private readonly IERPDbContext _context;

    public CreateBiometricDeviceCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<int> Handle(CreateBiometricDeviceCommand request, CancellationToken cancellationToken)
    {
        var existing = await _context.BiometricDevices
            .AnyAsync(d => d.IpAddress == request.IpAddress, cancellationToken);

        if (existing)
        {
            throw new InvalidOperationException("يوجد جهاز مسجل بالفعل بنفس عنوان الـ IP.");
        }

        var device = new BiometricDevice
        {
            DeviceName = request.DeviceName,
            IpAddress = request.IpAddress,
            Port = request.Port,
            SerialNumber = request.SerialNumber,
            Location = request.Location,
            IsOnline = false,
            CreatedAt = DateTime.UtcNow
        };

        _context.BiometricDevices.Add(device);
        await _context.SaveChangesAsync(cancellationToken);

        return device.Id;
    }
}
