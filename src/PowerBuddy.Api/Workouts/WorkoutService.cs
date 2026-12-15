using PowerBuddy.Api.Auth;
using PowerBuddy.Api.Common;
using PowerBuddy.Api.Persistence;
using PowerBuddy.Api.Programs;

namespace PowerBuddy.Api.Workouts;

public sealed class WorkoutService(
    IWorkoutRepository workouts, IProgramRepository programs, TimeProvider clock, ILogger<WorkoutService> log) : IWorkoutService
{
    private const string ServiceName = nameof(WorkoutService);

    public Task<SessionCreateResult> CreateSessionAsync(Caller caller, CreateSessionRequest request, CancellationToken ct) =>
        ServiceCall.RunAsync(log, ServiceName, async () =>
        {
            var now = clock.GetUtcNow();

            // The app may create the id offline. Repeating the request returns the same session, not a second one.
            if (request.Id is { } existingId)
            {
                var owner = await workouts.FindSessionAthleteIdAsync(existingId, ct);
                if (owner is not null)
                {
                    if (owner != caller.Id) throw AppException.NotFound();
                    return new SessionCreateResult(false, await DetailOrNotFound(existingId, ct));
                }
            }

            var context = await programs.FindDayContextAsync(request.TrainingDayId, ct);
            if (context is null || context.AthleteId != caller.Id) throw AppException.NotFound();

            var session = new WorkoutSession
            {
                Id = request.Id ?? Guid.NewGuid(), AthleteId = caller.Id, TrainingDayId = request.TrainingDayId,
                ProgramVersionId = context.VersionId, SessionDate = request.SessionDate,
                Status = SessionStatus.NotStarted, CreatedAt = now, UpdatedAt = now,
            };
            // Snapshot the exercise list now, so the session keeps its own names even if the program changes later.
            var prescribed = await workouts.ListPrescribedExercisesAsync(request.TrainingDayId, ct);
            workouts.AddSession(session, prescribed.Select(e => new PerformedExercise
            {
                Id = Guid.NewGuid(), WorkoutSessionId = session.Id, PrescribedExerciseId = e.Id,
                ExerciseNameSnapshot = e.ExerciseName, SortOrder = e.SortOrder, Status = PerformedExerciseStatus.Pending,
            }));
            await workouts.SaveChangesAsync(ct);
            return new SessionCreateResult(true, await DetailOrNotFound(session.Id, ct));
        });

    public Task<IList<SessionSummaryResponse>> ListOwnSessionsAsync(Caller caller, CancellationToken ct) =>
        ServiceCall.RunAsync(log, ServiceName, () => workouts.ListSessionsAsync(caller.Id, ct));

    public Task<IList<SessionSummaryResponse>> ListAllSessionsAsync(CancellationToken ct) =>
        ServiceCall.RunAsync(log, ServiceName, () => workouts.ListSessionsAsync(null, ct));

    public Task<SessionDetailResponse> GetSessionAsync(Caller caller, Guid sessionId, CancellationToken ct) =>
        ServiceCall.RunAsync(log, ServiceName, async () =>
        {
            var athleteId = await workouts.FindSessionAthleteIdAsync(sessionId, ct);
            if (athleteId is null || !caller.CanView(athleteId.Value)) throw AppException.NotFound();
            return await DetailOrNotFound(sessionId, ct);
        });

    public Task<SessionDetailResponse> UpdateSessionAsync(Caller caller, Guid sessionId, UpdateSessionRequest request, CancellationToken ct) =>
        ServiceCall.RunAsync(log, ServiceName, async () =>
        {
            var session = await workouts.FindOwnedSessionAsync(sessionId, caller.Id, ct) ?? throw AppException.NotFound();
            session.StartedAt = request.StartedAt;
            session.SessionNotes = request.SessionNotes;
            session.UpdatedAt = clock.GetUtcNow();
            await workouts.SaveChangesAsync(ct);
            return await DetailOrNotFound(sessionId, ct);
        });

    public Task<SessionDetailResponse> CompleteSessionAsync(Caller caller, Guid sessionId, CancellationToken ct) =>
        ServiceCall.RunAsync(log, ServiceName, async () =>
        {
            var session = await workouts.FindOwnedSessionAsync(sessionId, caller.Id, ct) ?? throw AppException.NotFound();
            var now = clock.GetUtcNow();
            session.Status = SessionStatus.Completed;
            session.CompletedAt ??= now;
            session.UpdatedAt = now;
            await workouts.SaveChangesAsync(ct);
            return await DetailOrNotFound(sessionId, ct);
        });

    public Task<SetUpsertResult> UpsertSetAsync(Caller caller, CreatePerformedSetRequest request, CancellationToken ct) =>
        ServiceCall.RunAsync(log, ServiceName, async () =>
        {
            var now = clock.GetUtcNow();

            // Offline retries reuse the client id, so a repeated upload updates the same row instead of adding one.
            // shortcut: two identical uploads racing each other can hit the unique index and return 500; a retry then succeeds, upgrade to a DB-level upsert if this shows up.
            var existing = await workouts.FindSetByClientIdAsync(caller.Id, request.ClientRecordId, ct);
            if (existing is not null)
            {
                Apply(existing, request, now);
                await workouts.SaveChangesAsync(ct);
                return new SetUpsertResult(false, ToSet(existing));
            }

            var exercise = await workouts.FindOwnedExerciseAsync(request.PerformedExerciseId, caller.Id, ct) ?? throw AppException.NotFound();
            if (await workouts.SetNumberRecordedAsync(exercise.Id, request.SetNumber, ct))
                throw AppException.Conflict($"Set {request.SetNumber} is already recorded for this exercise.");

            var set = new PerformedSet
            {
                Id = Guid.NewGuid(), PerformedExerciseId = exercise.Id, AthleteId = caller.Id,
                ClientRecordId = request.ClientRecordId, SetNumber = request.SetNumber, RecordedAt = now, UpdatedAt = now,
            };
            Apply(set, request, now);
            workouts.AddSet(set);
            await workouts.SaveChangesAsync(ct);
            return new SetUpsertResult(true, ToSet(set));
        });

    public Task<PerformedSetResponse> UpdateSetAsync(Caller caller, Guid setId, UpdatePerformedSetRequest request, CancellationToken ct) =>
        ServiceCall.RunAsync(log, ServiceName, async () =>
        {
            var set = await workouts.FindOwnedSetAsync(setId, caller.Id, ct) ?? throw AppException.NotFound();
            Apply(set, request, clock.GetUtcNow());
            await workouts.SaveChangesAsync(ct);
            return ToSet(set);
        });

    public Task<PerformedSetResponse> GetSetAsync(Caller caller, Guid setId, CancellationToken ct) =>
        ServiceCall.RunAsync(log, ServiceName, async () =>
        {
            var set = await workouts.FindOwnedSetAsync(setId, caller.Id, ct) ?? throw AppException.NotFound();
            return ToSet(set);
        });

    private async Task<SessionDetailResponse> DetailOrNotFound(Guid sessionId, CancellationToken ct) =>
        await workouts.GetSessionDetailAsync(sessionId, ct) ?? throw AppException.NotFound();

    private static void Apply(PerformedSet set, PerformedSetValues v, DateTimeOffset now)
    {
        set.ActualReps = v.ActualReps;
        set.ActualWeightKg = v.ActualWeightKg;
        set.ActualEffort = v.ActualEffort;
        set.EffortScale = v.EffortScale;
        set.Completed = v.Completed;
        set.Notes = v.Notes;
        set.RecordedAt = v.RecordedAt ?? set.RecordedAt;
        set.UpdatedAt = now;
    }

    private static PerformedSetResponse ToSet(PerformedSet s) => new(
        s.Id, s.ClientRecordId, s.SetNumber, s.ActualReps, s.ActualWeightKg, s.ActualEffort, s.EffortScale,
        s.Completed, s.Notes, s.RecordedAt, s.UpdatedAt);
}
