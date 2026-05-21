using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.HR.Entities;
using ERPSystem.Domain.HR.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.HR.Attendance.Commands;

public class DailyAttendanceItem
{
    public int EmployeeId { get; set; }
    public AttendanceStatus Status { get; set; }
    public TimeSpan? CheckInTime { get; set; }
    public TimeSpan? CheckOutTime { get; set; }
    public TimeSpan? CheckInTime2 { get; set; }
    public TimeSpan? CheckOutTime2 { get; set; }
    public string? Notes { get; set; }
}

public class SaveDailyAttendanceCommand : IRequest<bool>
{
    public DateTime Date { get; set; }
    public List<DailyAttendanceItem> Items { get; set; } = new();
    public string Username { get; set; } = string.Empty;
}

public class SaveDailyAttendanceCommandHandler : IRequestHandler<SaveDailyAttendanceCommand, bool>
{
    private readonly IERPDbContext _context;

    public SaveDailyAttendanceCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(SaveDailyAttendanceCommand request, CancellationToken cancellationToken)
    {
        var targetDate = request.Date.Date;

        foreach (var item in request.Items)
        {
            var record = await _context.AttendanceRecords
                .FirstOrDefaultAsync(a => a.EmployeeId == item.EmployeeId && a.Date == targetDate, cancellationToken);

            DateTime? fullCheckIn = null;
            DateTime? fullCheckOut = null;
            DateTime? fullCheckIn2 = null;
            DateTime? fullCheckOut2 = null;

            if (item.CheckInTime.HasValue)
            {
                fullCheckIn = targetDate.Add(item.CheckInTime.Value);
            }
            if (item.CheckOutTime.HasValue)
            {
                fullCheckOut = targetDate.Add(item.CheckOutTime.Value);
            }
            if (item.CheckInTime2.HasValue)
            {
                fullCheckIn2 = targetDate.Add(item.CheckInTime2.Value);
            }
            if (item.CheckOutTime2.HasValue)
            {
                fullCheckOut2 = targetDate.Add(item.CheckOutTime2.Value);
            }

            if (record == null)
            {
                record = new AttendanceRecord
                {
                    EmployeeId = item.EmployeeId,
                    Date = targetDate,
                    Status = item.Status,
                    CheckInTime = fullCheckIn,
                    CheckOutTime = fullCheckOut,
                    CheckInTime2 = fullCheckIn2,
                    CheckOutTime2 = fullCheckOut2,
                    Notes = item.Notes,
                    CreatedAt = DateTime.UtcNow,
                    CreatedBy = request.Username
                };
                _context.AttendanceRecords.Add(record);
            }
            else
            {
                // If it's OnLeave, do not overwrite unless explicitly requested or if it's changing from OnLeave.
                // But for web daily sheet, overwrite is fine since manager has authority.
                record.Status = item.Status;
                record.CheckInTime = fullCheckIn;
                record.CheckOutTime = fullCheckOut;
                record.CheckInTime2 = fullCheckIn2;
                record.CheckOutTime2 = fullCheckOut2;
                record.Notes = item.Notes;
                record.UpdatedAt = DateTime.UtcNow;
                record.UpdatedBy = request.Username;
            }
        }

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
