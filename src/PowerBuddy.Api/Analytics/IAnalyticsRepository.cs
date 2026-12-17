namespace PowerBuddy.Api.Analytics;

public interface IAnalyticsRepository
{
    Task<List<MeasuredSet>> ListMeasuredSetsAsync(Guid athleteId, CancellationToken ct);
    // Null when the session does not exist.
    Task<SessionData?> LoadSessionAsync(Guid sessionId, CancellationToken ct);
    Task<TrendSource> LoadTrendSourceAsync(Guid athleteId, CancellationToken ct);
}
