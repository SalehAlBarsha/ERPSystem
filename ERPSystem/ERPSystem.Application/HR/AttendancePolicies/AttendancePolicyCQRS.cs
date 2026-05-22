using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.HR.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.HR.AttendancePolicies;

// DTO
public class AttendancePolicyDto
{
    public int Id { get; set; }
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public TimeSpan StartTime1 { get; set; }
    public TimeSpan EndTime1 { get; set; }
    public TimeSpan? StartTime2 { get; set; }
    public TimeSpan? EndTime2 { get; set; }
    public int LateGracePeriodMinutes { get; set; }
    public int EarlyLeaveGracePeriodMinutes { get; set; }
    public bool IsActive { get; set; }
}

// Queries
public class GetAttendancePoliciesQuery : IRequest<List<AttendancePolicyDto>> { }

public class GetAttendancePoliciesQueryHandler : IRequestHandler<GetAttendancePoliciesQuery, List<AttendancePolicyDto>>
{
    private readonly IERPDbContext _context;
    public GetAttendancePoliciesQueryHandler(IERPDbContext context) => _context = context;

    public async Task<List<AttendancePolicyDto>> Handle(GetAttendancePoliciesQuery request, CancellationToken cancellationToken)
    {
        return await _context.AttendancePolicies
            .Select(p => new AttendancePolicyDto
            {
                Id = p.Id,
                NameAr = p.NameAr,
                NameEn = p.NameEn,
                StartTime1 = p.StartTime1,
                EndTime1 = p.EndTime1,
                StartTime2 = p.StartTime2,
                EndTime2 = p.EndTime2,
                LateGracePeriodMinutes = p.LateGracePeriodMinutes,
                EarlyLeaveGracePeriodMinutes = p.EarlyLeaveGracePeriodMinutes,
                IsActive = p.IsActive
            }).ToListAsync(cancellationToken);
    }
}

// Commands
public class CreateAttendancePolicyCommand : IRequest<int>
{
    public string NameAr { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public TimeSpan StartTime1 { get; set; }
    public TimeSpan EndTime1 { get; set; }
    public TimeSpan? StartTime2 { get; set; }
    public TimeSpan? EndTime2 { get; set; }
    public int LateGracePeriodMinutes { get; set; }
    public int EarlyLeaveGracePeriodMinutes { get; set; }
    public bool IsActive { get; set; }
}

public class CreateAttendancePolicyCommandHandler : IRequestHandler<CreateAttendancePolicyCommand, int>
{
    private readonly IERPDbContext _context;
    public CreateAttendancePolicyCommandHandler(IERPDbContext context) => _context = context;

    public async Task<int> Handle(CreateAttendancePolicyCommand request, CancellationToken cancellationToken)
    {
        var policy = new AttendancePolicy
        {
            NameAr = request.NameAr,
            NameEn = request.NameEn,
            StartTime1 = request.StartTime1,
            EndTime1 = request.EndTime1,
            StartTime2 = request.StartTime2,
            EndTime2 = request.EndTime2,
            LateGracePeriodMinutes = request.LateGracePeriodMinutes,
            EarlyLeaveGracePeriodMinutes = request.EarlyLeaveGracePeriodMinutes,
            IsActive = request.IsActive
        };

        _context.AttendancePolicies.Add(policy);
        await _context.SaveChangesAsync(cancellationToken);
        return policy.Id;
    }
}
