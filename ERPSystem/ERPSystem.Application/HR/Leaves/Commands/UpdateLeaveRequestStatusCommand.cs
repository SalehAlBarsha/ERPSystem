using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.HR.Entities;
using ERPSystem.Domain.HR.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.HR.Leaves.Commands;

public class UpdateLeaveRequestStatusCommand : IRequest<bool>
{
    public int Id { get; set; }
    public LeaveStatus Status { get; set; }
    public string Username { get; set; } = string.Empty;
}

public class UpdateLeaveRequestStatusCommandHandler : IRequestHandler<UpdateLeaveRequestStatusCommand, bool>
{
    private readonly IERPDbContext _context;

    public UpdateLeaveRequestStatusCommandHandler(IERPDbContext context)
    {
        _context = context;
    }

    public async Task<bool> Handle(UpdateLeaveRequestStatusCommand request, CancellationToken cancellationToken)
    {
        var leave = await _context.LeaveRequests
            .Include(l => l.Employee)
            .FirstOrDefaultAsync(l => l.Id == request.Id, cancellationToken);

        if (leave == null) return false;
        if (leave.Status != LeaveStatus.Pending)
        {
            throw new InvalidOperationException("لا يمكن تعديل حالة طلب إجازة غير معلق.");
        }

        // Get the approver user
        var user = await _context.AppUsers
            .FirstOrDefaultAsync(u => u.Username == request.Username, cancellationToken);

        leave.Status = request.Status;
        leave.ApprovedById = user?.Id;
        leave.ApprovedAt = DateTime.UtcNow;
        leave.UpdatedBy = request.Username;
        leave.UpdatedAt = DateTime.UtcNow;

        // If approved, deduct allocation and create or update daily AttendanceRecords as OnLeave
        if (request.Status == LeaveStatus.Approved)
        {
            if (leave.LeaveType != LeaveType.Unpaid)
            {
                var year = leave.StartDate.Year;
                var allocation = await _context.LeaveAllocations
                    .FirstOrDefaultAsync(a => a.EmployeeId == leave.EmployeeId &&
                                              a.LeaveType == leave.LeaveType &&
                                              a.Year == year, cancellationToken);

                if (allocation == null)
                {
                    throw new InvalidOperationException("لا يوجد رصيد إجازات مخصص لهذا الموظف لهذا العام ونوع الإجازة المختار.");
                }

                var duration = (leave.EndDate.Date - leave.StartDate.Date).Days + 1;
                var remainingDays = allocation.AllocatedDays - allocation.UsedDays;

                if (remainingDays < duration)
                {
                    throw new InvalidOperationException($"رصيد الإجازات المتبقي غير كافٍ للاعتماد. المتبقي: {remainingDays} يوم، المطلوب: {duration} يوم.");
                }

                allocation.UsedDays += duration;
                allocation.UpdatedAt = DateTime.UtcNow;
                allocation.UpdatedBy = request.Username;
            }

            var startDate = leave.StartDate.Date;
            var endDate = leave.EndDate.Date;

            for (var date = startDate; date <= endDate; date = date.AddDays(1))
            {
                var attendance = await _context.AttendanceRecords
                    .FirstOrDefaultAsync(a => a.EmployeeId == leave.EmployeeId && a.Date == date, cancellationToken);

                if (attendance == null)
                {
                    attendance = new AttendanceRecord
                    {
                        EmployeeId = leave.EmployeeId,
                        Date = date,
                        Status = AttendanceStatus.OnLeave,
                        Notes = $"إجازة معتمدة: {GetLeaveTypeName(leave.LeaveType)}",
                        CreatedAt = DateTime.UtcNow,
                        CreatedBy = request.Username
                    };
                    _context.AttendanceRecords.Add(attendance);
                }
                else
                {
                    attendance.Status = AttendanceStatus.OnLeave;
                    attendance.Notes = $"تعديل إلى إجازة معتمدة: {GetLeaveTypeName(leave.LeaveType)}";
                    attendance.UpdatedAt = DateTime.UtcNow;
                    attendance.UpdatedBy = request.Username;
                }
            }
        }

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }

    private string GetLeaveTypeName(LeaveType type)
    {
        return type switch
        {
            LeaveType.Annual => "سنوية",
            LeaveType.Sick => "مرضية",
            LeaveType.Unpaid => "بدون راتب",
            LeaveType.Emergency => "طارئة",
            LeaveType.Maternity => "أمومة",
            LeaveType.Paternity => "أبوة",
            _ => "أخرى"
        };
    }
}
