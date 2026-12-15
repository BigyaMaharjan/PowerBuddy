using Microsoft.AspNetCore.Identity;
using PowerBuddy.Api.Common;

namespace PowerBuddy.Api.Auth;

public sealed class AuthService(SignInManager<AppUser> signIn, UserManager<AppUser> users, ILogger<AuthService> log) : IAuthService
{
    private const string ServiceName = nameof(AuthService);

    public Task<MeResponse?> LoginAsync(LoginRequest request) =>
        ServiceCall.RunAsync<MeResponse?>(log, ServiceName, async () =>
        {
            var result = await signIn.PasswordSignInAsync(request.Email, request.Password, isPersistent: false, lockoutOnFailure: true);
            // Every failure gets the same answer, so the response does not reveal which accounts exist.
            if (!result.Succeeded) return null;

            var user = await users.FindByEmailAsync(request.Email);
            return await ToMe(user!);
        });

    public Task LogoutAsync() =>
        ServiceCall.ExecuteAsync(log, ServiceName, () => signIn.SignOutAsync());

    public Task<MeResponse?> MeAsync(Guid userId) =>
        ServiceCall.RunAsync<MeResponse?>(log, ServiceName, async () =>
        {
            var user = await users.FindByIdAsync(userId.ToString());
            if (user is null) return null;
            return await ToMe(user);
        });

    private async Task<MeResponse> ToMe(AppUser user) =>
        new(user.Id, user.Email!, user.DisplayName, await users.GetRolesAsync(user));
}
