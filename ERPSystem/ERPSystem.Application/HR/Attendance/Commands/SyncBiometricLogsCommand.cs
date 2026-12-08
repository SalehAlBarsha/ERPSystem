using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.HR.Entities;
using ERPSystem.Domain.HR.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.HR.Attendance.Commands;

public class BiometricLogDto
{
    public string EmployeeNumber { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; }
    public string DeviceId { get; set; } = string.Empty;
}

public class SyncBiometricLogsCommand : IRequest<bool>
{
    public List<BiometricLogDto> Logs { get; set; } = new();
}

public class SyncBiometricLogsCommandHandler : IRequestHandler<SyncBiometricLogsCommand, bool>
{
    private readonly IERPDbContext _context;

    public SyncBiometricLogsCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(SyncBiometricLogsCommand request, CancellationToken cancellationToken)
    {
        var logs = request.Logs.OrderBy(l => l.Timestamp).ToList();
        if (logs.Count == 0)
            return true;

        var employeeNumbers = logs.Select(l => l.EmployeeNumber).Distinct().ToList();

        var employees = await _context.Employees
            .AsNoTracking()
            .Include(e => e.AttendancePolicy)
            .Where(e => employeeNumbers.Contains(e.EmployeeNumber))
            .ToDictionaryAsync(e => e.EmployeeNumber, cancellationToken);

        var employeeIds = employees.Values.Select(e => e.Id).Distinct().ToList();
        var minDate = logs.Min(l => l.Timestamp.Date);
        var maxDate = logs.Max(l => l.Timestamp.Date);

        var existingRecords = employeeIds.Count > 0
            ? await _context.AttendanceRecords
                .Where(r => employeeIds.Contains(r.EmployeeId) && r.Date >= minDate && r.Date <= maxDate)
                .ToListAsync(cancellationToken)
            : new List<AttendanceRecord>();

        var recordMap = existingRecords
            .GroupBy(r => (r.EmployeeId, r.Date.Date))
            .ToDictionary(g => g.Key, g => g.First());

        foreach (var log in logs)
        {
            if (!employees.TryGetValue(log.EmployeeNumber, out var employee))
                continue;

            var dateOnly = log.Timestamp.Date;
            var key = (employee.Id, dateOnly);

            recordMap.TryGetValue(key, out var record);

            if (record == null)
            {
                // First punch of the day: Check-In 1
                int lateMinutes = CalculateLateMinutes(employee.AttendancePolicy, dateOnly, log.Timestamp, isShift2: false);
                record = new AttendanceRecord
                {
                    EmployeeId = employee.Id,
                    Date = dateOnly,
                    Status = lateMinutes > 0 ? AttendanceStatus.Late : AttendanceStatus.Present,
                    CheckInTime = log.Timestamp,
                    CheckInDevice = log.DeviceId,
                    Notes = "تم التسجيل عبر جهاز البصمة",
                    LateMinutes = lateMinutes > 0 ? lateMinutes : null,
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = "BiometricSystem"
                };
                _context.AttendanceRecords.Add(record);
                recordMap[key] = record;
            }
            else
            {
                if (!record.CheckInTime.HasValue)
                {
                    int lateMinutes = CalculateLateMinutes(employee.AttendancePolicy, dateOnly, log.Timestamp, isShift2: false);
                    record.CheckInTime = log.Timestamp;
                    record.CheckInDevice = log.DeviceId;
                    record.Status = lateMinutes > 0 ? AttendanceStatus.Late : AttendanceStatus.Present;
                    record.LateMinutes = lateMinutes > 0 ? lateMinutes : null;
                    record.UpdatedAt = DateTime.UtcNow;
                    record.UpdatedBy = "BiometricSystem";
                }
                else if (!record.CheckOutTime.HasValue)
                {
                    // Check-Out 1
                    int earlyLeave = CalculateEarlyLeaveMinutes(employee.AttendancePolicy, dateOnly, log.Timestamp, isShift2: false);
                    record.CheckOutTime = log.Timestamp;
                    record.CheckOutDevice = log.DeviceId;
                    record.EarlyLeaveMinutes = earlyLeave > 0 ? earlyLeave : null;
                    record.UpdatedAt = DateTime.UtcNow;
                    record.UpdatedBy = "BiometricSystem";
                }
                else if (!record.CheckInTime2.HasValue)
                {
                    // Check-In 2
                    int lateMinutes = CalculateLateMinutes(employee.AttendancePolicy, dateOnly, log.Timestamp, isShift2: true);
                    record.CheckInTime2 = log.Timestamp;
                    record.CheckInDevice2 = log.DeviceId;
                    if (lateMinutes > 0)
                        record.LateMinutes = (record.LateMinutes ?? 0) + lateMinutes;
                    record.UpdatedAt = DateTime.UtcNow;
                    record.UpdatedBy = "BiometricSystem";
                }
                else if (!record.CheckOutTime2.HasValue)
                {
                    // Check-Out 2
                    int earlyLeave = CalculateEarlyLeaveMinutes(employee.AttendancePolicy, dateOnly, log.Timestamp, isShift2: true);
                    record.CheckOutTime2 = log.Timestamp;
                    record.CheckOutDevice2 = log.DeviceId;
                    if (earlyLeave > 0)
                        record.EarlyLeaveMinutes = (record.EarlyLeaveMinutes ?? 0) + earlyLeave;
                    record.UpdatedAt = DateTime.UtcNow;
                    record.UpdatedBy = "BiometricSystem";
                }
            }
        }

        await _context.SaveChangesAsync(cancellationToken);

        return true;
    }

    private int CalculateLateMinutes(AttendancePolicy? policy, DateTime dateOnly, DateTime checkInTime, bool isShift2)
    {
        if (policy == null || !policy.IsActive) return 0;

        var expectedTime = (isShift2 && policy.StartTime2.HasValue) ? policy.StartTime2.Value : policy.StartTime1;
        var expectedDateTime = dateOnly.Add(expectedTime);
        var lateThreshold = expectedDateTime.AddMinutes(policy.LateGracePeriodMinutes);

        if (checkInTime > lateThreshold)
        {
            return (int)(checkInTime - expectedDateTime).TotalMinutes;
        }
        return 0;
    }

    private int CalculateEarlyLeaveMinutes(AttendancePolicy? policy, DateTime dateOnly, DateTime checkOutTime, bool isShift2)
    {
        if (policy == null || !policy.IsActive) return 0;

        TimeSpan? expectedTime = null;
        if (isShift2 && policy.EndTime2.HasValue)
            expectedTime = policy.EndTime2.Value;
        else if (!isShift2)
            expectedTime = policy.EndTime1;

        if (!expectedTime.HasValue) return 0;

        var expectedDateTime = dateOnly.Add(expectedTime.Value);
        var earlyLeaveThreshold = expectedDateTime.AddMinutes(-policy.EarlyLeaveGracePeriodMinutes);

        if (checkOutTime < earlyLeaveThreshold)
        {
            return (int)(expectedDateTime - checkOutTime).TotalMinutes;
        }
        return 0;
    }
}
