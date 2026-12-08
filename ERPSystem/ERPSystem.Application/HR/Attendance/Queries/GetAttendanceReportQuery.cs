using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.HR.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.HR.Attendance.Queries;

public class AttendanceReportDto
{
    public int Year { get; set; }
    public int Month { get; set; }
    public List<EmployeeAttendanceSummaryDto> Summaries { get; set; } = new();
    public List<AttendanceRecordDetailDto> IndividualRecords { get; set; } = new();
}

public class EmployeeAttendanceSummaryDto
{
    public int EmployeeId { get; set; }
    public string EmployeeNumber { get; set; } = string.Empty;
    public string EmployeeNameAr { get; set; } = string.Empty;
    public string DepartmentName { get; set; } = string.Empty;
    public string PositionName { get; set; } = string.Empty;
    public int PresentCount { get; set; }
    public int AbsentCount { get; set; }
    public int LateCount { get; set; }
    public int OnLeaveCount { get; set; }
    public int TotalLateMinutes { get; set; }
    public int TotalEarlyLeaveMinutes { get; set; }
    public double TotalWorkHours { get; set; }
}

public class AttendanceRecordDetailDto
{
    public int Id { get; set; }
    public DateTime Date { get; set; }
    public AttendanceStatus Status { get; set; }
    public DateTime? CheckInTime { get; set; }
    public DateTime? CheckOutTime { get; set; }
    public DateTime? CheckInTime2 { get; set; }
    public DateTime? CheckOutTime2 { get; set; }
    public string? CheckInDevice { get; set; }
    public string? CheckOutDevice { get; set; }
    public string? CheckInDevice2 { get; set; }
    public string? CheckOutDevice2 { get; set; }
    public double? CheckInLatitude { get; set; }
    public double? CheckInLongitude { get; set; }
    public double? CheckOutLatitude { get; set; }
    public double? CheckOutLongitude { get; set; }
    public double? CheckInLatitude2 { get; set; }
    public double? CheckInLongitude2 { get; set; }
    public double? CheckOutLatitude2 { get; set; }
    public double? CheckOutLongitude2 { get; set; }
    public int? LateMinutes { get; set; }
    public int? EarlyLeaveMinutes { get; set; }
    public string? Notes { get; set; }
}

public class GetAttendanceReportQuery : IRequest<AttendanceReportDto>
{
    public int Year { get; set; }
    public int Month { get; set; }
    public int? EmployeeId { get; set; }
}

public class GetAttendanceReportQueryHandler : IRequestHandler<GetAttendanceReportQuery, AttendanceReportDto>
{
    private readonly IERPDbContext _context;

    public GetAttendanceReportQueryHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<AttendanceReportDto> Handle(GetAttendanceReportQuery request, CancellationToken cancellationToken)
    {
        var startDate = new DateTime(request.Year, request.Month, 1);
        var endDate = startDate.AddMonths(1).AddDays(-1);

        var report = new AttendanceReportDto
        {
            Year = request.Year,
            Month = request.Month
        };

        // Fetch all active employees
        var employeesQuery = _context.Employees
            .Include(e => e.Department)
            .Include(e => e.Position)
            .Where(e => e.IsActive);

        if (request.EmployeeId.HasValue)
        {
            employeesQuery = employeesQuery.Where(e => e.Id == request.EmployeeId.Value);
        }

        var employees = await employeesQuery.ToListAsync(cancellationToken);

        // Fetch attendance records for this month (filtered by employee if specified)
        var recordsQuery = _context.AttendanceRecords
            .AsNoTracking()
            .Where(a => a.Date >= startDate && a.Date <= endDate);

        if (request.EmployeeId.HasValue)
        {
            recordsQuery = recordsQuery.Where(a => a.EmployeeId == request.EmployeeId.Value);
        }

        var records = await recordsQuery.ToListAsync(cancellationToken);

        foreach (var emp in employees)
        {
            var empRecords = records.Where(r => r.EmployeeId == emp.Id).ToList();

            var summary = new EmployeeAttendanceSummaryDto
            {
                EmployeeId = emp.Id,
                EmployeeNumber = emp.EmployeeNumber,
                EmployeeNameAr = $"{emp.FirstNameAr} {emp.LastNameAr}",
                DepartmentName = emp.Department?.NameAr ?? "غير محدد",
                PositionName = emp.Position?.TitleAr ?? "غير محدد",
                PresentCount = empRecords.Count(r => r.Status == AttendanceStatus.Present || r.Status == AttendanceStatus.Late),
                AbsentCount = empRecords.Count(r => r.Status == AttendanceStatus.Absent),
                LateCount = empRecords.Count(r => r.Status == AttendanceStatus.Late),
                OnLeaveCount = empRecords.Count(r => r.Status == AttendanceStatus.OnLeave),
                TotalLateMinutes = empRecords.Sum(r => r.LateMinutes ?? 0),
                TotalEarlyLeaveMinutes = empRecords.Sum(r => r.EarlyLeaveMinutes ?? 0)
            };

            // Calculate work hours
            double totalWorkHours = 0;
            foreach (var rec in empRecords)
            {
                if (rec.CheckInTime.HasValue && rec.CheckOutTime.HasValue)
                {
                    totalWorkHours += (rec.CheckOutTime.Value - rec.CheckInTime.Value).TotalHours;
                }
                if (rec.CheckInTime2.HasValue && rec.CheckOutTime2.HasValue)
                {
                    totalWorkHours += (rec.CheckOutTime2.Value - rec.CheckInTime2.Value).TotalHours;
                }
            }
            summary.TotalWorkHours = Math.Round(totalWorkHours, 2);

            report.Summaries.Add(summary);

            // If we are querying a single employee, populate individual records
            if (request.EmployeeId.HasValue)
            {
                report.IndividualRecords = empRecords.Select(r => new AttendanceRecordDetailDto
                {
                    Id = r.Id,
                    Date = r.Date,
                    Status = r.Status,
                    CheckInTime = r.CheckInTime,
                    CheckOutTime = r.CheckOutTime,
                    CheckInTime2 = r.CheckInTime2,
                    CheckOutTime2 = r.CheckOutTime2,
                    CheckInDevice = r.CheckInDevice,
                    CheckOutDevice = r.CheckOutDevice,
                    CheckInDevice2 = r.CheckInDevice2,
                    CheckOutDevice2 = r.CheckOutDevice2,
                    CheckInLatitude = r.CheckInLatitude,
                    CheckInLongitude = r.CheckInLongitude,
                    CheckOutLatitude = r.CheckOutLatitude,
                    CheckOutLongitude = r.CheckOutLongitude,
                    CheckInLatitude2 = r.CheckInLatitude2,
                    CheckInLongitude2 = r.CheckInLongitude2,
                    CheckOutLatitude2 = r.CheckOutLatitude2,
                    CheckOutLongitude2 = r.CheckOutLongitude2,
                    LateMinutes = r.LateMinutes,
                    EarlyLeaveMinutes = r.EarlyLeaveMinutes,
                    Notes = r.Notes
                }).OrderBy(r => r.Date).ToList();
            }
        }

        return report;
    }
}
