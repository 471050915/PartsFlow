using PartsFlow.Domain.Common;

namespace PartsFlow.Domain.Rbac;

public class AppUser : BaseEntity
{
    public string Username { get; set; } = null!;
    public string PasswordHash { get; set; } = null!;
    public string RealName { get; set; } = null!;
    public string? Phone { get; set; }
    public bool Status { get; set; } = true;
}

public class Role : BaseEntity
{
    public string RoleCode { get; set; } = null!;
    public string Name { get; set; } = null!;
    public bool IsBuiltin { get; set; } = true;
}

public class Permission : BaseEntity
{
    public string PermCode { get; set; } = null!;
    public string Name { get; set; } = null!;
    public string Domain { get; set; } = null!;
}

public class UserRole
{
    public long UserId { get; set; }
    public long RoleId { get; set; }
}

public class RolePermission
{
    public long RoleId { get; set; }
    public long PermId { get; set; }
}
