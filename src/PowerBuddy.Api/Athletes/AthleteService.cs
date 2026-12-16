using Microsoft.AspNetCore.Identity;
using PowerBuddy.Api.Auth;
using PowerBuddy.Api.Common;

namespace PowerBuddy.Api.Athletes;

// Coaches create athlete accounts. Invitations by email are a later step.
public sealed class AthleteService(UserManager<AppUser> users, TimeProvider clock, ILogger<AthleteService> log) : IAthleteService
{
    private const string ServiceName = nameof(AthleteService);

    public Task<AthleteResponse> CreateAsync(Caller coach, CreateAthleteRequest request, CancellationToken ct) =>
        ServiceCall.RunAsync(log, ServiceName, async () =>
        {
            var now = clock.GetUtcNow();
            var user = new AppUser { UserName = request.Email, Email = request.Email, EmailConfirmed = true, DisplayName = request.DisplayName, CreatedAt = now };
            var created = await users.CreateAsync(user, request.Password);
            if (!created.Succeeded)
                throw AppException.BadRequest(string.Join(" ", created.Errors.Select(e => e.Description)));
            await users.AddToRoleAsync(user, Roles.Athlete);
            return new AthleteResponse(user.Id, user.Email!, user.DisplayName, now);
        });

    public Task<IList<AthleteResponse>> ListAsync(CancellationToken ct) =>
        ServiceCall.RunAsync<IList<AthleteResponse>>(log, ServiceName, async () =>
            (await users.GetUsersInRoleAsync(Roles.Athlete))
                .OrderBy(u => u.DisplayName)
                .Select(u => new AthleteResponse(u.Id, u.Email!, u.DisplayName, u.CreatedAt))
                .ToList());
}
