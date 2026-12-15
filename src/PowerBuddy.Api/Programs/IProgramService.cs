using PowerBuddy.Api.Auth;

namespace PowerBuddy.Api.Programs;

public interface IProgramService
{
    Task<IList<ProgramResponse>> ListActiveAsync(Caller caller, CancellationToken ct);
    Task<IList<VersionSummaryResponse>> ListVersionsAsync(Caller caller, Guid programId, CancellationToken ct);
    Task<VersionDetailResponse> GetVersionAsync(Caller caller, Guid versionId, CancellationToken ct);
    Task<DayDetailResponse> GetDayAsync(Caller caller, Guid trainingDayId, CancellationToken ct);
}
