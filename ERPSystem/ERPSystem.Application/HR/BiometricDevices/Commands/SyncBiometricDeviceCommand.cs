using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Application.HR.Attendance.Commands;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.HR.BiometricDevices.Commands;

public class SyncBiometricDeviceCommand : IRequest<bool>
{
    public int Id { get; set; }
}

public class SyncBiometricDeviceCommandHandler : IRequestHandler<SyncBiometricDeviceCommand, bool>
{
    private readonly IERPDbContext _context;
    private readonly IMediator _mediator;

    public SyncBiometricDeviceCommandHandler(IERPDbContext context, IMediator mediator)
    {
        _context = context;
        _mediator = mediator;
    }

    public async Task<bool> Handle(SyncBiometricDeviceCommand request, CancellationToken cancellationToken)
    {
        var device = await _context.BiometricDevices
            .FirstOrDefaultAsync(d => d.Id == request.Id, cancellationToken);

        if (device == null)
        {
            throw new InvalidOperationException("جهاز البصمة غير موجود.");
        }

        // Simulate connecting to the device (assume it's successful and online)
        device.IsOnline = true;
        device.LastSyncTime = DateTime.UtcNow;
        device.UpdatedAt = DateTime.UtcNow;

        // Fetch up to 5 employees to generate mock logs for
        var employees = await _context.Employees
            .Include(e => e.AttendancePolicy)
            .Take(5)
            .ToListAsync(cancellationToken);

        if (employees.Any())
        {
            var mockLogs = new List<BiometricLogDto>();
            var random = new Random();
            var today = DateTime.Today;

            foreach (var employee in employees)
            {
                var policy = employee.AttendancePolicy;
                var startTime = policy?.StartTime1 ?? new TimeSpan(8, 0, 0);
                var endTime = policy?.EndTime1 ?? new TimeSpan(17, 0, 0);

                // Check-in: Randomize slightly around the start time (-10 to +20 minutes) to simulate real arrivals
                var checkInOffset = random.Next(-10, 21);
                var checkInTime = today.Add(startTime).AddMinutes(checkInOffset);

                mockLogs.Add(new BiometricLogDto
                {
                    EmployeeNumber = employee.EmployeeNumber,
                    Timestamp = checkInTime,
                    DeviceId = device.SerialNumber ?? device.DeviceName
                });

                // Check-out: Randomize slightly around the end time (-5 to +15 minutes)
                var checkOutOffset = random.Next(-5, 16);
                var checkOutTime = today.Add(endTime).AddMinutes(checkOutOffset);

                mockLogs.Add(new BiometricLogDto
                {
                    EmployeeNumber = employee.EmployeeNumber,
                    Timestamp = checkOutTime,
                    DeviceId = device.SerialNumber ?? device.DeviceName
                });
            }

            // Execute the biometric logs sync logic
            await _mediator.Send(new SyncBiometricLogsCommand { Logs = mockLogs }, cancellationToken);
        }

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
