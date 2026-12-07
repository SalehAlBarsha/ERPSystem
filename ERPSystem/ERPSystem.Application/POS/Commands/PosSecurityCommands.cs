using ERPSystem.Application.Common.Interfaces;
using ERPSystem.Domain.Identity.Entities;
using ERPSystem.Domain.POS.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ERPSystem.Application.POS.Commands;

public class VerifySupervisorPinCommand : IRequest<VerifySupervisorPinResult>
{
    public string Pin { get; set; } = string.Empty;
    public int? CurrentUserId { get; set; }
    public string ActionName { get; set; } = string.Empty;
    public int? SessionId { get; set; }
    public string? Details { get; set; }
}

public class VerifySupervisorPinResult
{
    public bool Approved { get; set; }
    public int? SupervisorUserId { get; set; }
    public string? SupervisorName { get; set; }
    public string? Message { get; set; }
}

public class VerifySupervisorPinCommandHandler : IRequestHandler<VerifySupervisorPinCommand, VerifySupervisorPinResult>
{
    private readonly IERPDbContext _context;
    private static readonly HashSet<string> SupervisorPermissionCodes = new(StringComparer.OrdinalIgnoreCase)
    {
        "PosSession.HardClose",
        "PosOrder.Refund",
        "PosOrder.Edit",
        "PosOrder.Discount",
        "POS.Order.Discount"
    };

    public VerifySupervisorPinCommandHandler(IERPDbContext context) => _context = context;

    public async Task<VerifySupervisorPinResult> Handle(VerifySupervisorPinCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Pin))
        {
            return new VerifySupervisorPinResult { Approved = false, Message = "يرجى إدخال رمز المشرف (PIN)." };
        }

        var activeUsersWithPin = await _context.AppUsers
            .Include(u => u.Roles)
                .ThenInclude(r => r.Permissions)
                    .ThenInclude(rp => rp.Permission)
            .Where(u => u.IsActive && u.PosPinHash != null && u.PosPinHash != "")
            .ToListAsync(cancellationToken);

        if (!activeUsersWithPin.Any())
        {
            return new VerifySupervisorPinResult
            {
                Approved = false,
                Message = "لم يتم تعيين رمز PIN لأي مشرف في النظام. يرجى تعيين رمز PIN للمشرف من شاشة إدارة المستخدمين."
            };
        }

        AppUser? matchedSupervisor = null;
        foreach (var user in activeUsersWithPin)
        {
            bool isSupervisor = user.Roles.Any(r =>
                r.NameEn == "System Admin" || r.NameEn == "Admin" || r.NameAr == "مدير النظام" ||
                r.Permissions.Any(rp => rp.Permission != null && SupervisorPermissionCodes.Contains(rp.Permission.Code)));

            if (!isSupervisor) continue;

            if (BCrypt.Net.BCrypt.Verify(request.Pin.Trim(), user.PosPinHash))
            {
                matchedSupervisor = user;
                break;
            }
        }

        if (matchedSupervisor == null)
        {
            return new VerifySupervisorPinResult
            {
                Approved = false,
                Message = "رمز المشرف غير صحيح أو المستخدم لا يملك صلاحيات الإشراف."
            };
        }

        _context.AuditLogs.Add(new AuditLog
        {
            UserId = matchedSupervisor.Id,
            UserName = matchedSupervisor.Username,
            Action = $"POS_SupervisorApproval:{request.ActionName}",
            EntityType = "PosSession",
            EntityId = request.SessionId?.ToString(),
            NewValues = $"Approved by {matchedSupervisor.FullNameAr} (Requested by UserId={request.CurrentUserId}). {request.Details}",
            Timestamp = DateTime.UtcNow
        });
        await _context.SaveChangesAsync(cancellationToken);

        return new VerifySupervisorPinResult
        {
            Approved = true,
            SupervisorUserId = matchedSupervisor.Id,
            SupervisorName = matchedSupervisor.FullNameAr
        };
    }
}

public class SetUserPosPinCommand : IRequest<bool>
{
    public int UserId { get; set; }
    public string? Pin { get; set; }
}

public class SetUserPosPinCommandHandler : IRequestHandler<SetUserPosPinCommand, bool>
{
    private readonly IERPDbContext _context;
    public SetUserPosPinCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(SetUserPosPinCommand request, CancellationToken cancellationToken)
    {
        var user = await _context.AppUsers.FindAsync(new object[] { request.UserId }, cancellationToken)
            ?? throw new Exception("المستخدم غير موجود.");

        if (string.IsNullOrWhiteSpace(request.Pin))
        {
            user.PosPinHash = null;
        }
        else
        {
            var trimmed = request.Pin.Trim();
            if (trimmed.Length < 4 || trimmed.Length > 8 || !trimmed.All(char.IsDigit))
                throw new Exception("رمز PIN يجب أن يتكون من 4 إلى 8 أرقام.");

            user.PosPinHash = BCrypt.Net.BCrypt.HashPassword(trimmed);
        }

        user.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}

public class CancelPosOrderCommand : IRequest<bool>
{
    public int OrderId { get; set; }
    public string? Reason { get; set; }
}

public class CancelPosOrderCommandHandler : IRequestHandler<CancelPosOrderCommand, bool>
{
    private readonly IERPDbContext _context;
    public CancelPosOrderCommandHandler(IERPDbContext context) => _context = context;

    public async Task<bool> Handle(CancelPosOrderCommand request, CancellationToken cancellationToken)
    {
        var order = await _context.PosOrders
            .Include(o => o.Session)
            .FirstOrDefaultAsync(o => o.Id == request.OrderId, cancellationToken)
            ?? throw new Exception("الفاتورة غير موجودة.");

        if (order.Status != PosOrderStatus.Draft)
            throw new Exception("يمكن إلغاء المسودات فقط. لإلغاء فاتورة مكتملة يرجى إصدار فاتورة مرتجع.");

        if (order.Session.Status != PosSessionStatus.Open)
            throw new Exception("الوردية غير مفتوحة.");

        order.Status = PosOrderStatus.Cancelled;
        order.Notes = string.IsNullOrWhiteSpace(request.Reason) ? order.Notes : $"{order.Notes} | سبب الإلغاء: {request.Reason}";
        order.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
