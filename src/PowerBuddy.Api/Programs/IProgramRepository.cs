namespace PowerBuddy.Api.Programs;

// Which athlete a training day belongs to, and the version it was prescribed in.
public sealed record DayContext(Guid VersionId, Guid AthleteId);

public interface IProgramRepository
{
    // athleteId null = every athlete's active programs.
    Task<IList<ProgramResponse>> ListActiveAsync(Guid? athleteId, CancellationToken ct);
    Task<Guid?> FindProgramAthleteIdAsync(Guid programId, CancellationToken ct);
    Task<IList<VersionSummaryResponse>> ListVersionsAsync(Guid programId, CancellationToken ct);
    Task<Guid?> FindVersionAthleteIdAsync(Guid versionId, CancellationToken ct);
    Task<VersionDetailResponse?> GetVersionAsync(Guid versionId, CancellationToken ct);
    Task<DayContext?> FindDayContextAsync(Guid trainingDayId, CancellationToken ct);
    Task<DayDetailResponse?> GetDayAsync(Guid trainingDayId, CancellationToken ct);
}
