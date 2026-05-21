using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.HR.Entities;
using ERPSystem.Domain.HR.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.HR.Attendance.Commands;

public class MobileCheckInCommand : IRequest<bool>
{
    public int UserId { get; set; }
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public string DeviceIdentifier { get; set; } = string.Empty;
    public string? Notes { get; set; }
}

public class MobileCheckInCommandHandler : IRequestHandler<MobileCheckInCommand, bool>
{
    private readonly IERPDbContext _context;

    public MobileCheckInCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(MobileCheckInCommand request, CancellationToken cancellationToken)
    {
        // Resolve Employee from UserId
        var employee = await _context.Employees
            .FirstOrDefaultAsync(e => e.UserId == request.UserId, cancellationToken);

        if (employee == null)
        {
            throw new InvalidOperationException("المستخدم غير مرتبط بأي موظف في النظام.");
        }

        var today = DateTime.UtcNow.Date; // Using UTC date or Local date? Let's use today's local date or just DateTime.Today.
        // Let's use local Libyan time or standard local time
        var localNow = DateTime.Now;
        var dateOnly = localNow.Date;

        // Check if attendance record already exists for today
        var record = await _context.AttendanceRecords
            .FirstOrDefaultAsync(r => r.EmployeeId == employee.Id && r.Date == dateOnly, cancellationToken);

        // Fetch Grace Period from settings (default to 15 mins)
        int gracePeriodMins = 15;
        var setting = await _context.SystemSettings
            .FirstOrDefaultAsync(s => s.Key == "HRGracePeriodMinutes", cancellationToken);
        if (setting != null && int.TryParse(setting.Value, out int mins))
        {
            gracePeriodMins = mins;
        }

        // Determine Status: Standard shift start is 08:00 AM. Grace period applies.
        var shiftStart = dateOnly.AddHours(8); // 08:00 AM
        var lateThreshold = shiftStart.AddMinutes(gracePeriodMins);

        var status = AttendanceStatus.Present;
        if (localNow > lateThreshold)
        {
            status = AttendanceStatus.Late;
        }

        if (record == null)
        {
            record = new AttendanceRecord
            {
                EmployeeId = employee.Id,
                Date = dateOnly,
                Status = status,
                CheckInTime = localNow,
                CheckInLatitude = request.Latitude,
                CheckInLongitude = request.Longitude,
                CheckInDevice = request.DeviceIdentifier,
                Notes = request.Notes ?? "تسجيل دخول الفترة الأولى من الجوال",
                CreatedAt = DateTime.UtcNow,
                CreatedBy = employee.EmployeeNumber
            };
            _context.AttendanceRecords.Add(record);
        }
        else
        {
            // If they are on approved leave, don't overwrite!
            if (record.Status == AttendanceStatus.OnLeave)
            {
                throw new InvalidOperationException("لا يمكن تسجيل الحضور، الموظف لديه إجازة معتمدة اليوم.");
            }

            if (!record.CheckInTime.HasValue)
            {
                record.Status = status;
                record.CheckInTime = localNow;
                record.CheckInLatitude = request.Latitude;
                record.CheckInLongitude = request.Longitude;
                record.CheckInDevice = request.DeviceIdentifier;
                record.Notes = (record.Notes ?? "") + " | تسجيل دخول الفترة الأولى من الجوال";
                record.UpdatedAt = DateTime.UtcNow;
                record.UpdatedBy = employee.EmployeeNumber;
            }
            else if (!record.CheckInTime2.HasValue)
            {
                if (record.Status == AttendanceStatus.Absent)
                {
                    record.Status = status;
                }
                record.CheckInTime2 = localNow;
                record.CheckInLatitude2 = request.Latitude;
                record.CheckInLongitude2 = request.Longitude;
                record.CheckInDevice2 = request.DeviceIdentifier;
                record.Notes = (record.Notes ?? "") + " | تسجيل دخول الفترة الثانية من الجوال";
                record.UpdatedAt = DateTime.UtcNow;
                record.UpdatedBy = employee.EmployeeNumber;
            }
            else
            {
                throw new InvalidOperationException("لقد قمت بتسجيل الدخول للفترتين بالفعل لهذا اليوم.");
            }
        }

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
