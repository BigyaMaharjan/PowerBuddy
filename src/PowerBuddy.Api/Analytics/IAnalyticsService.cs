using PowerBuddy.Api.Auth;

namespace PowerBuddy.Api.Analytics;

public interface IAnalyticsService
{
    Task<IList<WeeklyVolume>> WeeklyVolumeAsync(Caller caller, Guid? athleteId, CancellationToken ct);
    Task<IList<MeasuredSet>> ExerciseHistoryAsync(Caller caller, string exercise, Guid? athleteId, CancellationToken ct);
    Task<IList<PersonalRecord>> PersonalRecordsAsync(Caller caller, Guid? athleteId, CancellationToken ct);
}
