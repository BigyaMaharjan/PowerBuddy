using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using PowerBuddy.Api.Auth;

namespace PowerBuddy.Api.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<AppUser, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<GoogleDriveConnection> GoogleDriveConnections => Set<GoogleDriveConnection>();
    public DbSet<DriveFile> DriveFiles => Set<DriveFile>();
    public DbSet<TrainingProgram> Programs => Set<TrainingProgram>();
    public DbSet<ProgramVersion> ProgramVersions => Set<ProgramVersion>();
    public DbSet<TrainingWeek> TrainingWeeks => Set<TrainingWeek>();
    public DbSet<TrainingDay> TrainingDays => Set<TrainingDay>();
    public DbSet<PrescribedExercise> PrescribedExercises => Set<PrescribedExercise>();
    public DbSet<PrescribedSet> PrescribedSets => Set<PrescribedSet>();
    public DbSet<WorkoutSession> WorkoutSessions => Set<WorkoutSession>();
    public DbSet<PerformedExercise> PerformedExercises => Set<PerformedExercise>();
    public DbSet<PerformedSet> PerformedSets => Set<PerformedSet>();
    public DbSet<SyncRun> SyncRuns => Set<SyncRun>();
    public DbSet<WorkbookImportRun> WorkbookImports => Set<WorkbookImportRun>();
    public DbSet<ImportWarning> ImportWarnings => Set<ImportWarning>();
    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);

        // Enums as readable text, matching the spec's VARCHAR status columns.
        b.Entity<ProgramVersion>().Property(p => p.ImportStatus).HasConversion<string>().HasMaxLength(30);
        b.Entity<WorkoutSession>().Property(p => p.Status).HasConversion<string>().HasMaxLength(30);
        b.Entity<PerformedExercise>().Property(p => p.Status).HasConversion<string>().HasMaxLength(30);
        b.Entity<SyncRun>().Property(p => p.Status).HasConversion<string>().HasMaxLength(30);
        b.Entity<SyncRun>().Property(p => p.TriggerType).HasConversion<string>().HasMaxLength(30);
        b.Entity<ImportWarning>().Property(p => p.Severity).HasConversion<string>().HasMaxLength(20);

        b.Entity<GoogleDriveConnection>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.GoogleSubjectId).HasMaxLength(255);
            e.Property(x => x.GrantedScopes).HasColumnType("text");
        });

        b.Entity<DriveFile>(e =>
        {
            e.HasKey(x => x.Id);
            // Null for manually uploaded workbooks, which have no Drive connection.
            e.HasOne(x => x.Connection).WithMany().HasForeignKey(x => x.ConnectionId);
            e.HasIndex(x => new { x.ConnectionId, x.GoogleFileId, x.AthleteId }).IsUnique();
            e.HasIndex(x => new { x.AthleteId, x.IsActiveSource });
            e.Property(x => x.GoogleFileId).HasMaxLength(255);
            e.Property(x => x.FileName).HasMaxLength(500);
            e.Property(x => x.MimeType).HasMaxLength(255);
            e.Property(x => x.DriveVersion).HasMaxLength(100);
            e.Property(x => x.Checksum).HasMaxLength(128);
        });

        b.Entity<TrainingProgram>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(200);
            e.HasIndex(x => new { x.AthleteId, x.Name }).IsUnique();
        });

        b.Entity<ProgramVersion>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasOne<TrainingProgram>().WithMany().HasForeignKey(x => x.ProgramId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<DriveFile>().WithMany().HasForeignKey(x => x.DriveFileId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.ProgramId, x.VersionNumber }).IsUnique();
            e.HasIndex(x => new { x.ProgramId, x.ContentHash });
            e.Property(x => x.ContentHash).HasMaxLength(128);
            e.Property(x => x.SheetName).HasMaxLength(200);
            e.Property(x => x.SourceDriveVersion).HasMaxLength(100);
            e.Property(x => x.ImportSummaryJson).HasColumnType("jsonb");
            e.HasMany(x => x.Weeks).WithOne().HasForeignKey(w => w.ProgramVersionId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<TrainingWeek>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.ProgramVersionId, x.WeekNumber }).IsUnique();
            e.HasMany(x => x.Days).WithOne().HasForeignKey(d => d.TrainingWeekId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<TrainingDay>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.TrainingWeekId, x.DayNumber }).IsUnique();
            e.Property(x => x.Name).HasMaxLength(150);
            e.Property(x => x.SourceReference).HasMaxLength(100);
            e.HasMany(x => x.Exercises).WithOne().HasForeignKey(x => x.TrainingDayId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<PrescribedExercise>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.ExerciseName).HasMaxLength(200);
            e.Property(x => x.Variation).HasMaxLength(200);
            e.Property(x => x.Tempo).HasMaxLength(30);
            e.Property(x => x.Rest).HasMaxLength(30);
            e.Property(x => x.SourceReference).HasMaxLength(100);
            e.HasMany(x => x.Sets).WithOne().HasForeignKey(s => s.PrescribedExerciseId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<PrescribedSet>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.PrescribedExerciseId, x.SetNumber }).IsUnique();
            e.Property(x => x.TargetWeightKg).HasPrecision(7, 2);
            e.Property(x => x.TargetEffort).HasPrecision(4, 2);
            e.Property(x => x.EffortScale).HasMaxLength(20);
            e.Property(x => x.RawIntensity).HasMaxLength(50);
            e.Property(x => x.SourceReference).HasMaxLength(100);
        });

        b.Entity<WorkoutSession>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.AthleteId, x.SessionDate });
            e.HasIndex(x => x.ProgramVersionId);
            e.HasIndex(x => x.TrainingDayId);
            e.HasOne<TrainingDay>().WithMany().HasForeignKey(x => x.TrainingDayId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ProgramVersion>().WithMany().HasForeignKey(x => x.ProgramVersionId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany<PerformedExercise>().WithOne().HasForeignKey(x => x.WorkoutSessionId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<PerformedExercise>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasOne<PrescribedExercise>().WithMany().HasForeignKey(x => x.PrescribedExerciseId).OnDelete(DeleteBehavior.SetNull);
            e.Property(x => x.ExerciseNameSnapshot).HasMaxLength(200);
            e.Property(x => x.VideoUrl).HasColumnType("text");
            e.HasMany(x => x.Sets).WithOne().HasForeignKey(s => s.PerformedExerciseId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<PerformedSet>(e =>
        {
            e.HasKey(x => x.Id);
            // Idempotency: a retried offline upload with the same client id cannot create a second set.
            e.HasIndex(x => new { x.AthleteId, x.ClientRecordId }).IsUnique();
            e.HasIndex(x => new { x.AthleteId, x.RecordedAt });
            e.Property(x => x.ActualWeightKg).HasPrecision(7, 2);
            e.Property(x => x.ActualEffort).HasPrecision(4, 2);
            e.Property(x => x.EffortScale).HasMaxLength(20);
        });

        b.Entity<SyncRun>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.DriveFileId, x.StartedAt });
            e.Property(x => x.DetectedDriveVersion).HasMaxLength(100);
            e.Property(x => x.ErrorCode).HasMaxLength(100);
        });

        b.Entity<WorkbookImportRun>(e =>
        {
            e.ToTable("workbook_imports");
            e.HasKey(x => x.Id);
            e.HasOne<SyncRun>().WithMany().HasForeignKey(x => x.SyncRunId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.Warnings).WithOne().HasForeignKey(w => w.WorkbookImportId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.ParserVersion).HasMaxLength(50);
            e.Property(x => x.Status).HasMaxLength(30);
        });

        b.Entity<ImportWarning>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.SheetName).HasMaxLength(200);
            e.Property(x => x.CellReference).HasMaxLength(50);
        });

        b.Entity<AuditEvent>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.OccurredAt);
            e.Property(x => x.EventType).HasMaxLength(100);
            e.Property(x => x.DetailsJson).HasColumnType("jsonb");
        });
    }
}
