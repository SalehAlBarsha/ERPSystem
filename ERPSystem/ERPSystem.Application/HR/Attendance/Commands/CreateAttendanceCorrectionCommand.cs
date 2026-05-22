using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.HR.Entities;
using ERPSystem.Domain.HR.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.HR.Attendance.Commands;

public class CreateAttendanceCorrectionCommand : IRequest<int>
{
    public int EmployeeId { get; set; }
    public DateTime Date { get; set; }
    public string ShiftType { get; set; } = "Period1"; // Period1, Period2
    public string PunchType { get; set; } = "CheckIn"; // CheckIn, CheckOut
    public TimeSpan CorrectTime { get; set; }
    public string Reason { get; set; } = string.Empty;
}

public class CreateAttendanceCorrectionCommandHandler : IRequestHandler<CreateAttendanceCorrectionCommand, int>
{
    private readonly IERPDbContext _context;

    public CreateAttendanceCorrectionCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<int> Handle(CreateAttendanceCorrectionCommand request, CancellationToken cancellationToken)
    {
        // Check if there is an existing pending correction request for the same employee, date, shift, and punch type
        var existing = await _context.AttendanceCorrections
            .AnyAsync(c => c.EmployeeId == request.EmployeeId &&
                           c.Date.Date == request.Date.Date &&
                           c.ShiftType == request.ShiftType &&
                           c.PunchType == request.PunchType &&
                           c.Status == LeaveStatus.Pending, cancellationToken);

        if (existing)
        {
            throw new InvalidOperationException("يوجد طلب تصحيح قيد الانتظار بالفعل لنفس اليوم والوردية ونوع البصمة.");
        }

        var correction = new AttendanceCorrection
        {
            EmployeeId = request.EmployeeId,
            Date = request.Date.Date,
            ShiftType = request.ShiftType,
            PunchType = request.PunchType,
            CorrectTime = request.CorrectTime,
            Reason = request.Reason,
            Status = LeaveStatus.Pending,
            CreatedAt = DateTime.UtcNow
        };

        _context.AttendanceCorrections.Add(correction);
        await _context.SaveChangesAsync(cancellationToken);

        return correction.Id;
    }
}
