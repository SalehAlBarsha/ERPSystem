using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.HR.Entities;
using ERPSystem.Domain.HR.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.HR.Attendance.Commands;

public class MobileCheckOutCommand : IRequest<bool>
{
    public int UserId { get; set; }
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public string DeviceIdentifier { get; set; } = string.Empty;
    public string? Notes { get; set; }
}

public class MobileCheckOutCommandHandler : IRequestHandler<MobileCheckOutCommand, bool>
{
    private readonly IERPDbContext _context;

    public MobileCheckOutCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(MobileCheckOutCommand request, CancellationToken cancellationToken)
    {
        // Resolve Employee from UserId
        var employee = await _context.Employees
            .FirstOrDefaultAsync(e => e.UserId == request.UserId, cancellationToken);

        if (employee == null)
        {
            throw new InvalidOperationException("المستخدم غير مرتبط بأي موظف في النظام.");
        }

        var localNow = DateTime.Now;
        var dateOnly = localNow.Date;

        // Check if attendance record exists for today
        var record = await _context.AttendanceRecords
            .FirstOrDefaultAsync(r => r.EmployeeId == employee.Id && r.Date == dateOnly, cancellationToken);

        if (record == null || !record.CheckInTime.HasValue)
        {
            throw new InvalidOperationException("لا يمكنك تسجيل الخروج بدون تسجيل الدخول أولاً.");
        }

        if (record.CheckOutTime.HasValue)
        {
            throw new InvalidOperationException("لقد قمت بتسجيل الخروج بالفعل لهذا اليوم.");
        }

        record.CheckOutTime = localNow;
        record.CheckOutLatitude = request.Latitude;
        record.CheckOutLongitude = request.Longitude;
        record.CheckOutDevice = request.DeviceIdentifier;
        record.Notes = record.Notes + " | تسجيل خروج من الجوال";
        record.UpdatedAt = DateTime.UtcNow;
        record.UpdatedBy = employee.EmployeeNumber;

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
