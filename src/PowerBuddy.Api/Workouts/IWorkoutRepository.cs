using PowerBuddy.Api.Persistence;

namespace PowerBuddy.Api.Workouts;

public interface IWorkoutRepository
{
    Task<Guid?> FindSessionAthleteIdAsync(Guid sessionId, CancellationToken ct);
    Task<WorkoutSession?> FindOwnedSessionAsync(Guid sessionId, Guid athleteId, CancellationToken ct);
    Task<SessionDetailResponse?> GetSessionDetailAsync(Guid sessionId, CancellationToken ct);
    // athleteId null = every athlete's sessions (coach review).
    Task<IList<SessionSummaryResponse>> ListSessionsAsync(Guid? athleteId, CancellationToken ct);
    Task<IList<PrescribedExercise>> ListPrescribedExercisesAsync(Guid trainingDayId, CancellationToken ct);
    void AddSession(WorkoutSession session, IEnumerable<PerformedExercise> exercises);
    Task<PerformedSet?> FindSetByClientIdAsync(Guid athleteId, Guid clientRecordId, CancellationToken ct);
    Task<PerformedExercise?> FindOwnedExerciseAsync(Guid performedExerciseId, Guid athleteId, CancellationToken ct);
    Task<bool> SetNumberRecordedAsync(Guid performedExerciseId, int setNumber, CancellationToken ct);
    void AddSet(PerformedSet set);
    Task<PerformedSet?> FindOwnedSetAsync(Guid setId, Guid athleteId, CancellationToken ct);
    Task SaveChangesAsync(CancellationToken ct);
}
