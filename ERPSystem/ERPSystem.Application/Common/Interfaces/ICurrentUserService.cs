namespace ERPSystem.Application.Common.Interfaces;

public interface ICurrentUserService
{
    string? UserId { get; }
    string Username { get; }
    bool IsSystemAdmin { get; }
}

public class DefaultCurrentUserService : ICurrentUserService
{
    public string? UserId => null;
    public string Username => "System";
    public bool IsSystemAdmin => true;
}
