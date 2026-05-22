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
            .Include(e => e.AttendancePolicy)
            .FirstOrDefaultAsync(e => e.UserId == request.UserId, cancellationToken);

        if (employee == null)
        {
            throw new InvalidOperationException("المستخدم غير مرتبط بأي موظف في النظام.");
        }

        // Use UTC for consistency with storage timestamps
        var utcNow = DateTime.UtcNow;
        var dateOnly = utcNow.Date;

        // Check if attendance record exists for today
        var record = await _context.AttendanceRecords
            .FirstOrDefaultAsync(r => r.EmployeeId == employee.Id && r.Date == dateOnly, cancellationToken);

        if (record == null)
        {
            throw new InvalidOperationException("لا يمكنك تسجيل الخروج بدون تسجيل الدخول أولاً.");
        }

        if (!record.CheckInTime.HasValue && !record.CheckInTime2.HasValue)
        {
            throw new InvalidOperationException("لا يمكنك تسجيل الخروج بدون تسجيل الدخول أولاً.");
        }

        if (record.CheckInTime.HasValue && !record.CheckOutTime.HasValue)
        {
            int earlyLeaveMinutes = 0;
            if (employee.AttendancePolicy != null && employee.AttendancePolicy.IsActive)
            {
                var policy = employee.AttendancePolicy;
                var expectedEndDateTime = dateOnly.Add(policy.EndTime1);
                var earlyLeaveThreshold = expectedEndDateTime.AddMinutes(-policy.EarlyLeaveGracePeriodMinutes);
                if (utcNow < earlyLeaveThreshold)
                {
                    earlyLeaveMinutes = (int)(expectedEndDateTime - utcNow).TotalMinutes;
                }
            }

            record.CheckOutTime = utcNow;
            record.CheckOutLatitude = request.Latitude;
            record.CheckOutLongitude = request.Longitude;
            record.CheckOutDevice = request.DeviceIdentifier;
            record.EarlyLeaveMinutes = earlyLeaveMinutes > 0 ? earlyLeaveMinutes : null;
            record.Notes = (record.Notes ?? "") + " | تسجيل خروج الفترة الأولى من الجوال";
            record.UpdatedAt = DateTime.UtcNow;
            record.UpdatedBy = employee.EmployeeNumber;
        }
        else if (record.CheckInTime2.HasValue && !record.CheckOutTime2.HasValue)
        {
            int earlyLeaveMinutes = 0;
            if (employee.AttendancePolicy != null && employee.AttendancePolicy.IsActive && employee.AttendancePolicy.EndTime2.HasValue)
            {
                var policy = employee.AttendancePolicy;
                var expectedEndDateTime = dateOnly.Add(policy.EndTime2.Value);
                var earlyLeaveThreshold = expectedEndDateTime.AddMinutes(-policy.EarlyLeaveGracePeriodMinutes);
                if (utcNow < earlyLeaveThreshold)
                {
                    earlyLeaveMinutes = (int)(expectedEndDateTime - utcNow).TotalMinutes;
                }
            }

            record.CheckOutTime2 = utcNow;
            record.CheckOutLatitude2 = request.Latitude;
            record.CheckOutLongitude2 = request.Longitude;
            record.CheckOutDevice2 = request.DeviceIdentifier;
            if (earlyLeaveMinutes > 0)
            {
                record.EarlyLeaveMinutes = (record.EarlyLeaveMinutes ?? 0) + earlyLeaveMinutes;
            }
            record.Notes = (record.Notes ?? "") + " | تسجيل خروج الفترة الثانية من الجوال";
            record.UpdatedAt = DateTime.UtcNow;
            record.UpdatedBy = employee.EmployeeNumber;
        }
        else if (record.CheckOutTime.HasValue && !record.CheckInTime2.HasValue)
        {
            throw new InvalidOperationException("لا يمكنك تسجيل الخروج للفترة الثانية بدون تسجيل الدخول للفترة الثانية أولاً.");
        }
        else
        {
            throw new InvalidOperationException("لقد قمت بتسجيل الخروج للفترتين بالفعل لهذا اليوم.");
        }

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
