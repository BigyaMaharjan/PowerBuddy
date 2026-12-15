using System.Security.Claims;
using Microsoft.AspNetCore.Identity;

namespace PowerBuddy.Api.Auth;

// Roles are "Coach" and "Athlete" (IdentityRole<Guid>), replacing the spec's hand-rolled users/user_roles tables.
public sealed class AppUser : IdentityUser<Guid>
{
    public required string DisplayName { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public static class CurrentUser
{
    public static Guid Id(this ClaimsPrincipal principal) =>
        Guid.Parse(principal.FindFirstValue(ClaimTypes.NameIdentifier)!);
}

public static class Roles
{
    public const string Coach = "Coach";
    public const string Athlete = "Athlete";
}
