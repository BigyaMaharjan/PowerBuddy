namespace PowerBuddy.Api.Persistence;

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
