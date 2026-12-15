using System.Security.Claims;

namespace PowerBuddy.Api.Auth;

// The signed-in user as the services see it. HTTP types stay in the controllers.
public sealed record Caller(Guid Id, bool IsCoach)
{
    public static Caller From(ClaimsPrincipal user) => new(user.Id(), user.IsInRole(Roles.Coach));

    // Coaches read everyone's records; athletes read only their own.
    public bool CanView(Guid athleteId) => IsCoach || Id == athleteId;
}
