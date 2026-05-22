using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.HR.Entities;
using ERPSystem.Domain.HR.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.HR.Attendance.Commands;

public class UpdateAttendanceCorrectionStatusCommand : IRequest<bool>
{
    public int Id { get; set; }
    public LeaveStatus Status { get; set; } // Approved, Rejected
    public string? Notes { get; set; }
    public string? ApprovedByUsername { get; set; }
}

public class UpdateAttendanceCorrectionStatusCommandHandler : IRequestHandler<UpdateAttendanceCorrectionStatusCommand, bool>
{
    private readonly IERPDbContext _context;

    public UpdateAttendanceCorrectionStatusCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(UpdateAttendanceCorrectionStatusCommand request, CancellationToken cancellationToken)
    {
        var correction = await _context.AttendanceCorrections
            .Include(c => c.Employee)
            .ThenInclude(e => e.AttendancePolicy)
            .FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken);

        if (correction == null)
        {
            throw new InvalidOperationException("طلب تصحيح البصمة غير موجود.");
        }

        if (correction.Status != LeaveStatus.Pending)
        {
            throw new InvalidOperationException("تمت معالجة هذا الطلب مسبقاً.");
        }

        // Find approver user ID if available
        int? approverId = null;
        if (!string.IsNullOrEmpty(request.ApprovedByUsername))
        {
            var user = await _context.AppUsers
                .FirstOrDefaultAsync(u => u.Username == request.ApprovedByUsername, cancellationToken);
            if (user != null)
            {
                approverId = user.Id;
            }
        }

        correction.Status = request.Status;
        correction.Notes = request.Notes;
        correction.ApprovedById = approverId;
        correction.ApprovedAt = DateTime.UtcNow;
        correction.UpdatedAt = DateTime.UtcNow;
        correction.UpdatedBy = request.ApprovedByUsername ?? "System";

        if (request.Status == LeaveStatus.Approved)
        {
            var dateOnly = correction.Date.Date;
            var correctedDateTime = dateOnly.Add(correction.CorrectTime);

            var record = await _context.AttendanceRecords
                .FirstOrDefaultAsync(r => r.EmployeeId == correction.EmployeeId && r.Date == dateOnly, cancellationToken);

            if (record == null)
            {
                record = new AttendanceRecord
                {
                    EmployeeId = correction.EmployeeId,
                    Date = dateOnly,
                    Status = AttendanceStatus.Present,
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = request.ApprovedByUsername ?? "SystemCorrection"
                };
                _context.AttendanceRecords.Add(record);
            }

            // Update punch time based on shift and punch type
            if (correction.ShiftType == "Period1")
            {
                if (correction.PunchType == "CheckIn")
                {
                    record.CheckInTime = correctedDateTime;
                    record.CheckInDevice = "Correction";
                }
                else if (correction.PunchType == "CheckOut")
                {
                    record.CheckOutTime = correctedDateTime;
                    record.CheckOutDevice = "Correction";
                }
            }
            else if (correction.ShiftType == "Period2")
            {
                if (correction.PunchType == "CheckIn")
                {
                    record.CheckInTime2 = correctedDateTime;
                    record.CheckInDevice2 = "Correction";
                }
                else if (correction.PunchType == "CheckOut")
                {
                    record.CheckOutTime2 = correctedDateTime;
                    record.CheckOutDevice2 = "Correction";
                }
            }

            // Recalculate late and early leave minutes based on policy
            var policy = correction.Employee.AttendancePolicy;
            if (policy != null && policy.IsActive)
            {
                int totalLate = 0;
                int totalEarly = 0;

                // Shift 1
                if (record.CheckInTime.HasValue)
                {
                    totalLate += CalculateLateMinutes(policy, dateOnly, record.CheckInTime.Value, isShift2: false);
                }
                if (record.CheckOutTime.HasValue)
                {
                    totalEarly += CalculateEarlyLeaveMinutes(policy, dateOnly, record.CheckOutTime.Value, isShift2: false);
                }

                // Shift 2
                if (record.CheckInTime2.HasValue)
                {
                    totalLate += CalculateLateMinutes(policy, dateOnly, record.CheckInTime2.Value, isShift2: true);
                }
                if (record.CheckOutTime2.HasValue)
                {
                    totalEarly += CalculateEarlyLeaveMinutes(policy, dateOnly, record.CheckOutTime2.Value, isShift2: true);
                }

                record.LateMinutes = totalLate > 0 ? totalLate : null;
                record.EarlyLeaveMinutes = totalEarly > 0 ? totalEarly : null;

                // Adjust overall status
                if (totalLate > 0)
                {
                    record.Status = AttendanceStatus.Late;
                }
                else
                {
                    record.Status = AttendanceStatus.Present;
                }
            }
            else
            {
                record.Status = AttendanceStatus.Present;
            }

            record.UpdatedAt = DateTime.UtcNow;
            record.UpdatedBy = request.ApprovedByUsername ?? "System";
        }

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }

    private int CalculateLateMinutes(AttendancePolicy policy, DateTime dateOnly, DateTime checkInTime, bool isShift2)
    {
        var expectedTime = (isShift2 && policy.StartTime2.HasValue) ? policy.StartTime2.Value : policy.StartTime1;
        var expectedDateTime = dateOnly.Add(expectedTime);
        var lateThreshold = expectedDateTime.AddMinutes(policy.LateGracePeriodMinutes);

        if (checkInTime > lateThreshold)
        {
            return (int)(checkInTime - expectedDateTime).TotalMinutes;
        }
        return 0;
    }

    private int CalculateEarlyLeaveMinutes(AttendancePolicy policy, DateTime dateOnly, DateTime checkOutTime, bool isShift2)
    {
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
