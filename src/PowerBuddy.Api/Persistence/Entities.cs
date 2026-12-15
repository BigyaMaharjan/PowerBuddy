namespace PowerBuddy.Api.Persistence;

public enum ImportStatus { Pending, Validated, Active, Failed, Superseded }
public enum SessionStatus { NotStarted, InProgress, Completed }
public enum PerformedExerciseStatus { Pending, Completed, Skipped }
public enum SyncStatus { Queued, Running, Succeeded, Failed, NoChange }
public enum SyncTrigger { Notification, Scheduled, Manual }
public enum ImportIssueSeverity { Info, Warning, Error }

public sealed class GoogleDriveConnection
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public required string GoogleSubjectId { get; set; }
    // Encrypted with ASP.NET Core Data Protection; never returned to the browser.
    public required string EncryptedRefreshToken { get; set; }
    public required string GrantedScopes { get; set; }
    public DateTimeOffset ConnectedAt { get; set; }
    public DateTimeOffset? LastValidatedAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
}

public sealed class DriveFile
{
    public Guid Id { get; set; }
    public Guid? ConnectionId { get; set; }
    public GoogleDriveConnection? Connection { get; set; }
    public required string GoogleFileId { get; set; }
    public required string FileName { get; set; }
    public required string MimeType { get; set; }
    public DateTimeOffset? DriveModifiedAt { get; set; }
    public string? DriveVersion { get; set; }
    public string? Checksum { get; set; }
    public bool IsActiveSource { get; set; }
    public DateTimeOffset? LastSyncedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class TrainingProgram
{
    public Guid Id { get; set; }
    public required string Name { get; set; }
    public Guid AthleteId { get; set; }
    public Guid CoachId { get; set; }
    public Guid? ActiveVersionId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

// An immutable imported snapshot. Once activated, its children are never edited.
public sealed class ProgramVersion
{
    public Guid Id { get; set; }
    public Guid ProgramId { get; set; }
    public Guid DriveFileId { get; set; }
    public int VersionNumber { get; set; }
    public string? SourceDriveVersion { get; set; }
    public DateTimeOffset? SourceModifiedAt { get; set; }
    public required string ContentHash { get; set; }
    public ImportStatus ImportStatus { get; set; }
    public DateTimeOffset ImportedAt { get; set; }
    public DateTimeOffset? ActivatedAt { get; set; }
    public string? ImportSummaryJson { get; set; }
    public required string SheetName { get; set; }
    public List<TrainingWeek> Weeks { get; set; } = [];
}

public sealed class TrainingWeek
{
    public Guid Id { get; set; }
    public Guid ProgramVersionId { get; set; }
    public int WeekNumber { get; set; }
    public int SortOrder { get; set; }
    public List<TrainingDay> Days { get; set; } = [];
}

public sealed class TrainingDay
{
    public Guid Id { get; set; }
    public Guid TrainingWeekId { get; set; }
    public int DayNumber { get; set; }
    public required string Name { get; set; }
    public DateOnly? ScheduledDate { get; set; }
    public string? Notes { get; set; }
    public int SortOrder { get; set; }
    public string? SourceReference { get; set; }
    public List<PrescribedExercise> Exercises { get; set; } = [];
}

public sealed class PrescribedExercise
{
    public Guid Id { get; set; }
    public Guid TrainingDayId { get; set; }
    public required string ExerciseName { get; set; }
    public string? Variation { get; set; }
    public string? Notes { get; set; }
    public int SortOrder { get; set; }
    public string? Tempo { get; set; }
    public string? Rest { get; set; }
    public string? SourceReference { get; set; }
    public List<PrescribedSet> Sets { get; set; } = [];
}

public sealed class PrescribedSet
{
    public Guid Id { get; set; }
    public Guid PrescribedExerciseId { get; set; }
    public int SetNumber { get; set; }
    public int? TargetRepsMin { get; set; }
    public int? TargetRepsMax { get; set; }
    public decimal? TargetWeightKg { get; set; }
    public decimal? TargetEffort { get; set; }
    public string? EffortScale { get; set; }
    public string? RawIntensity { get; set; }
    public string? SourceReference { get; set; }
}

public sealed class WorkoutSession
{
    public Guid Id { get; set; }
    public Guid AthleteId { get; set; }
    public Guid TrainingDayId { get; set; }
    // Pins the prescription the athlete actually saw; later imports never rewrite it.
    public Guid ProgramVersionId { get; set; }
    public DateOnly SessionDate { get; set; }
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public SessionStatus Status { get; set; }
    public string? SessionNotes { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class PerformedExercise
{
    public Guid Id { get; set; }
    public Guid WorkoutSessionId { get; set; }
    public Guid? PrescribedExerciseId { get; set; }
    public required string ExerciseNameSnapshot { get; set; }
    public int SortOrder { get; set; }
    public PerformedExerciseStatus Status { get; set; }
    public string? Notes { get; set; }
    public string? VideoUrl { get; set; }
    public List<PerformedSet> Sets { get; set; } = [];
}

public sealed class PerformedSet
{
    public Guid Id { get; set; }
    public Guid PerformedExerciseId { get; set; }
    // Scopes the client-generated id to one athlete so offline retries stay idempotent.
    public Guid AthleteId { get; set; }
    public Guid ClientRecordId { get; set; }
    public int SetNumber { get; set; }
    public int? ActualReps { get; set; }
    public decimal? ActualWeightKg { get; set; }
    public decimal? ActualEffort { get; set; }
    public string? EffortScale { get; set; }
    public bool Completed { get; set; }
    public string? Notes { get; set; }
    public DateTimeOffset RecordedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class SyncRun
{
    public Guid Id { get; set; }
    public Guid DriveFileId { get; set; }
    public SyncTrigger TriggerType { get; set; }
    public SyncStatus Status { get; set; }
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public string? DetectedDriveVersion { get; set; }
    public string? ErrorCode { get; set; }
    public string? ErrorMessage { get; set; }
    public int RetryCount { get; set; }
}

public sealed class WorkbookImportRun
{
    public Guid Id { get; set; }
    public Guid SyncRunId { get; set; }
    public Guid? ProgramVersionId { get; set; }
    public required string ParserVersion { get; set; }
    public required string Status { get; set; }
    public int WorksheetCount { get; set; }
    public int RecognizedSheetCount { get; set; }
    public DateTimeOffset ImportedAt { get; set; }
    public List<ImportWarning> Warnings { get; set; } = [];
}

public sealed class ImportWarning
{
    public Guid Id { get; set; }
    public Guid WorkbookImportId { get; set; }
    public string? SheetName { get; set; }
    public string? CellReference { get; set; }
    public ImportIssueSeverity Severity { get; set; }
    public required string Message { get; set; }
}

public sealed class AuditEvent
{
    public Guid Id { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
    public Guid? ActorUserId { get; set; }
    public required string EventType { get; set; }
    public string? DetailsJson { get; set; }
}
