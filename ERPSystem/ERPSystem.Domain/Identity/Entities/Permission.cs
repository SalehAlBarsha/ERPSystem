using ERPSystem.Domain.Common;

namespace ERPSystem.Domain.Identity.Entities;

public class Permission : BaseEntity
{
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string Module { get; set; } = string.Empty;
    public string Group { get; set; } = string.Empty;
}
