using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using PowerBuddy.Api.Auth;
using PowerBuddy.Api.Persistence;

namespace PowerBuddy.Api.Programs;

// Resource ownership, resolved from the database. Callers answer "not found" for anything the user may not see,
// so a response never confirms that another athlete's record exists.
public static class ProgramAccess
{
    public sealed record DayContext(Guid VersionId, Guid AthleteId);

    public static bool CanView(this ClaimsPrincipal user, Guid athleteId) =>
        user.IsInRole(Roles.Coach) || user.Id() == athleteId;

    public static Task<Guid?> AthleteOfVersionAsync(AppDbContext db, Guid versionId, CancellationToken ct) =>
        (from v in db.ProgramVersions
         join p in db.Programs on v.ProgramId equals p.Id
         where v.Id == versionId
         select (Guid?)p.AthleteId).FirstOrDefaultAsync(ct);

    public static Task<DayContext?> DayContextAsync(AppDbContext db, Guid trainingDayId, CancellationToken ct) =>
        (from d in db.TrainingDays
         join w in db.TrainingWeeks on d.TrainingWeekId equals w.Id
         join v in db.ProgramVersions on w.ProgramVersionId equals v.Id
         join p in db.Programs on v.ProgramId equals p.Id
         where d.Id == trainingDayId
         select new DayContext(v.Id, p.AthleteId)).FirstOrDefaultAsync(ct);
}
