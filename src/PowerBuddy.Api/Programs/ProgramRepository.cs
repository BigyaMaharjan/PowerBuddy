using Microsoft.EntityFrameworkCore;
using PowerBuddy.Api.Persistence;

namespace PowerBuddy.Api.Programs;

public sealed class ProgramRepository(AppDbContext db) : IProgramRepository
{
    public async Task<IList<ProgramResponse>> ListActiveAsync(Guid? athleteId, CancellationToken ct) =>
        await db.Programs.AsNoTracking()
            .Where(p => p.ActiveVersionId != null && (athleteId == null || p.AthleteId == athleteId))
            .OrderBy(p => p.Name)
            .Select(p => new ProgramResponse(p.Id, p.Name, p.AthleteId, p.ActiveVersionId))
            .ToListAsync(ct);

    public Task<Guid?> FindProgramAthleteIdAsync(Guid programId, CancellationToken ct) =>
        db.Programs.AsNoTracking().Where(p => p.Id == programId).Select(p => (Guid?)p.AthleteId).FirstOrDefaultAsync(ct);

    public async Task<IList<VersionSummaryResponse>> ListVersionsAsync(Guid programId, CancellationToken ct) =>
        await db.ProgramVersions.AsNoTracking()
            .Where(v => v.ProgramId == programId)
            .OrderByDescending(v => v.VersionNumber)
            .Select(v => new VersionSummaryResponse(v.Id, v.VersionNumber, v.SheetName, v.ImportStatus, v.ImportedAt, v.ActivatedAt))
            .ToListAsync(ct);

    public Task<Guid?> FindVersionAthleteIdAsync(Guid versionId, CancellationToken ct) =>
        (from v in db.ProgramVersions
         join p in db.Programs on v.ProgramId equals p.Id
         where v.Id == versionId
         select (Guid?)p.AthleteId).FirstOrDefaultAsync(ct);

    public Task<VersionDetailResponse?> GetVersionAsync(Guid versionId, CancellationToken ct) =>
        db.ProgramVersions.AsNoTracking()
            .Where(v => v.Id == versionId)
            .Select(v => new VersionDetailResponse(
                v.Id, v.VersionNumber, v.SheetName, v.ImportStatus, v.ImportedAt, v.ActivatedAt,
                v.Weeks.OrderBy(w => w.SortOrder).Select(w => new WeekResponse(
                    w.Id, w.WeekNumber,
                    w.Days.OrderBy(d => d.SortOrder).Select(d => new DaySummaryResponse(d.Id, d.DayNumber, d.Name, d.ScheduledDate)).ToList())).ToList()))
            .FirstOrDefaultAsync(ct);

    public Task<DayContext?> FindDayContextAsync(Guid trainingDayId, CancellationToken ct) =>
        (from d in db.TrainingDays
         join w in db.TrainingWeeks on d.TrainingWeekId equals w.Id
         join v in db.ProgramVersions on w.ProgramVersionId equals v.Id
         join p in db.Programs on v.ProgramId equals p.Id
         where d.Id == trainingDayId
         select new DayContext(v.Id, p.AthleteId)).FirstOrDefaultAsync(ct);

    public Task<DayDetailResponse?> GetDayAsync(Guid trainingDayId, CancellationToken ct) =>
        db.TrainingDays.AsNoTracking()
            .Where(d => d.Id == trainingDayId)
            .Select(d => new DayDetailResponse(
                d.Id, d.DayNumber, d.Name, d.ScheduledDate, d.Notes,
                d.Exercises.OrderBy(e => e.SortOrder).Select(e => new ExerciseResponse(
                    e.Id, e.ExerciseName, e.Variation, e.Notes, e.SortOrder, e.Tempo, e.Rest,
                    e.Sets.OrderBy(s => s.SetNumber).Select(s => new PrescribedSetResponse(
                        s.SetNumber, s.TargetRepsMin, s.TargetRepsMax, s.TargetWeightKg, s.TargetEffort, s.EffortScale, s.RawIntensity)).ToList())).ToList()))
            .FirstOrDefaultAsync(ct);
}
