using Microsoft.AspNetCore.Identity;

namespace Kotoba.Infrastructure.Identity;

public class ApplicationUser : IdentityUser<Guid>
{
    public ApplicationUser()
    {
        Id = Guid.NewGuid();
        LockoutEnabled = true;

        CreatedAt = DateTime.UtcNow;
        UpdatedAt = CreatedAt;
    }

    public string DisplayName { get; set; } = string.Empty;

    public string TimeZone { get; set; } = "Asia/Bangkok";

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }
}