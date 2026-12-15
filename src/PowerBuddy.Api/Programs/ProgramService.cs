using PowerBuddy.Api.Auth;
using PowerBuddy.Api.Common;

namespace PowerBuddy.Api.Programs;

public sealed class ProgramService(IProgramRepository programs, ILogger<ProgramService> log) : IProgramService
{
    private const string ServiceName = nameof(ProgramService);

    public Task<IList<ProgramResponse>> ListActiveAsync(Caller caller, CancellationToken ct) =>
        ServiceCall.RunAsync(log, ServiceName, () => programs.ListActiveAsync(caller.IsCoach ? null : caller.Id, ct));

    public Task<IList<VersionSummaryResponse>> ListVersionsAsync(Caller caller, Guid programId, CancellationToken ct) =>
        ServiceCall.RunAsync(log, ServiceName, async () =>
        {
            var athleteId = await programs.FindProgramAthleteIdAsync(programId, ct);
            if (athleteId is null || !caller.CanView(athleteId.Value)) throw AppException.NotFound();
            return await programs.ListVersionsAsync(programId, ct);
        });

    public Task<VersionDetailResponse> GetVersionAsync(Caller caller, Guid versionId, CancellationToken ct) =>
        ServiceCall.RunAsync(log, ServiceName, async () =>
        {
            var athleteId = await programs.FindVersionAthleteIdAsync(versionId, ct);
            if (athleteId is null || !caller.CanView(athleteId.Value)) throw AppException.NotFound();
            return await programs.GetVersionAsync(versionId, ct) ?? throw AppException.NotFound();
        });

    public Task<DayDetailResponse> GetDayAsync(Caller caller, Guid trainingDayId, CancellationToken ct) =>
        ServiceCall.RunAsync(log, ServiceName, async () =>
        {
            var context = await programs.FindDayContextAsync(trainingDayId, ct);
            if (context is null || !caller.CanView(context.AthleteId)) throw AppException.NotFound();
            return await programs.GetDayAsync(trainingDayId, ct) ?? throw AppException.NotFound();
        });
}
