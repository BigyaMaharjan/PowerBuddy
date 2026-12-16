using PowerBuddy.Api.Auth;

namespace PowerBuddy.Api.Athletes;

public interface IAthleteService
{
    Task<AthleteResponse> CreateAsync(Caller coach, CreateAthleteRequest request, CancellationToken ct);
    Task<IList<AthleteResponse>> ListAsync(CancellationToken ct);
}
