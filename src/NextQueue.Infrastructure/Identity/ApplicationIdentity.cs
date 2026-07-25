using Microsoft.AspNetCore.Identity;

namespace NextQueue.Infrastructure.Identity;

public sealed class ApplicationUser : IdentityUser<Guid>
{
    public string DisplayName { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public bool MustChangePassword { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? LastLoginAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class ApplicationRole : IdentityRole<Guid>
{
    public ApplicationRole() { }
    public ApplicationRole(string name)
    {
        Id = Guid.CreateVersion7();
        Name = name;
        NormalizedName = name.ToUpperInvariant();
    }

    public string? Description { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

public static class ApplicationRoles
{
    public const string Admin = "ADMIN";
    public const string Operator = "OPERATOR";
    public const string Auditor = "AUDITOR";
    public const string Viewer = "VIEWER";

    public static readonly string[] All = [Admin, Operator, Auditor, Viewer];
}
