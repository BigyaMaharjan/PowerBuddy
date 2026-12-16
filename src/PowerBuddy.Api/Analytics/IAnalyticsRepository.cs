namespace PowerBuddy.Api.Analytics;

public interface IAnalyticsRepository
{
    Task<List<MeasuredSet>> ListMeasuredSetsAsync(Guid athleteId, CancellationToken ct);
}
