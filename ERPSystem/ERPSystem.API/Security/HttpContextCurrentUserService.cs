using ERPSystem.Application.Common.Extensions;
using ERPSystem.Application.Common.Interfaces;

namespace ERPSystem.API.Security;

public class HttpContextCurrentUserService : ICurrentUserService
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public HttpContextCurrentUserService(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public string? UserId => _httpContextAccessor.HttpContext?.User.GetUserIdString();

    public string Username =>
        _httpContextAccessor.HttpContext?.User.GetUsername()
        ?? _httpContextAccessor.HttpContext?.User.Identity?.Name
        ?? "System";

    public bool IsSystemAdmin =>
        _httpContextAccessor.HttpContext?.User.IsSystemAdmin() ?? false;
}
