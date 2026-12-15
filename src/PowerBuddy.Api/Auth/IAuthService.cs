namespace PowerBuddy.Api.Auth;

public interface IAuthService
{
    // Null when the credentials are rejected.
    Task<MeResponse?> LoginAsync(LoginRequest request);
    Task LogoutAsync();
    Task<MeResponse?> MeAsync(Guid userId);
}
