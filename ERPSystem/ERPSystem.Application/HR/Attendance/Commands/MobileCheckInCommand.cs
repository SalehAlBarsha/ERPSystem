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
            .Include(e => e.AttendancePolicy)
            .FirstOrDefaultAsync(e => e.UserId == request.UserId, cancellationToken);

        if (employee == null)
        {
            throw new InvalidOperationException("المستخدم غير مرتبط بأي موظف في النظام.");
        }

        // Use UTC for storage and date derivation to keep timestamps consistent across clients/servers.
        // Note: policy times are TimeSpan and assumed to be relative to server local day boundaries —
        // converting to local presentation should be handled in UI/reporting later if needed.
        var utcNow = DateTime.UtcNow;
        var dateOnly = utcNow.Date;

        // Check if attendance record already exists for today
        var record = await _context.AttendanceRecords
            .FirstOrDefaultAsync(r => r.EmployeeId == employee.Id && r.Date == dateOnly, cancellationToken);

        int lateMinutes = 0;
        var status = AttendanceStatus.Present;

        if (employee.AttendancePolicy != null && employee.AttendancePolicy.IsActive)
        {
            var policy = employee.AttendancePolicy;
            bool isShift2 = record != null && record.CheckInTime.HasValue;
            var expectedStartTime = isShift2 && policy.StartTime2.HasValue ? policy.StartTime2.Value : policy.StartTime1;
            var expectedStartDateTime = dateOnly.Add(expectedStartTime);
            var lateThreshold = expectedStartDateTime.AddMinutes(policy.LateGracePeriodMinutes);

            if (utcNow > lateThreshold)
            {
                status = AttendanceStatus.Late;
                lateMinutes = (int)(utcNow - expectedStartDateTime).TotalMinutes;
            }
        }
        else
        {
            // Fetch Grace Period from settings (default to 15 mins)
            int gracePeriodMins = 15;
            var setting = await _context.SystemSettings
                .FirstOrDefaultAsync(s => s.Key == "HRGracePeriodMinutes", cancellationToken);
            if (setting != null && int.TryParse(setting.Value, out int mins))
            {
                gracePeriodMins = mins;
            }

            var shiftStart = dateOnly.AddHours(8); // 08:00 AM
            var lateThreshold = shiftStart.AddMinutes(gracePeriodMins);

            if (utcNow > lateThreshold)
            {
                status = AttendanceStatus.Late;
                lateMinutes = (int)(utcNow - shiftStart).TotalMinutes;
            }
        }

        if (record == null)
        {
            record = new AttendanceRecord
            {
                EmployeeId = employee.Id,
                Date = dateOnly,
                Status = status,
                CheckInTime = utcNow,
                CheckInLatitude = request.Latitude,
                CheckInLongitude = request.Longitude,
                CheckInDevice = request.DeviceIdentifier,
                Notes = request.Notes ?? "تسجيل دخول الفترة الأولى من الجوال",
                LateMinutes = lateMinutes > 0 ? lateMinutes : null,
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
                record.CheckInTime = utcNow;
                record.CheckInLatitude = request.Latitude;
                record.CheckInLongitude = request.Longitude;
                record.CheckInDevice = request.DeviceIdentifier;
                record.LateMinutes = lateMinutes > 0 ? lateMinutes : null;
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
                record.CheckInTime2 = utcNow;
                record.CheckInLatitude2 = request.Latitude;
                record.CheckInLongitude2 = request.Longitude;
                record.CheckInDevice2 = request.DeviceIdentifier;
                if (lateMinutes > 0)
                {
                    record.LateMinutes = (record.LateMinutes ?? 0) + lateMinutes;
                }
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
