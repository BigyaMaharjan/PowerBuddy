using PowerBuddy.Api.Auth;

namespace PowerBuddy.Api.Workouts;

public interface IWorkoutService
{
    Task<SessionCreateResult> CreateSessionAsync(Caller caller, CreateSessionRequest request, CancellationToken ct);
    Task<IList<SessionSummaryResponse>> ListOwnSessionsAsync(Caller caller, CancellationToken ct);
    Task<IList<SessionSummaryResponse>> ListAllSessionsAsync(CancellationToken ct);
    Task<SessionDetailResponse> GetSessionAsync(Caller caller, Guid sessionId, CancellationToken ct);
    Task<SessionDetailResponse> UpdateSessionAsync(Caller caller, Guid sessionId, UpdateSessionRequest request, CancellationToken ct);
    Task<SessionDetailResponse> CompleteSessionAsync(Caller caller, Guid sessionId, CancellationToken ct);
    Task<SetUpsertResult> UpsertSetAsync(Caller caller, CreatePerformedSetRequest request, CancellationToken ct);
    Task<PerformedSetResponse> UpdateSetAsync(Caller caller, Guid setId, UpdatePerformedSetRequest request, CancellationToken ct);
    Task<PerformedSetResponse> GetSetAsync(Caller caller, Guid setId, CancellationToken ct);
}
