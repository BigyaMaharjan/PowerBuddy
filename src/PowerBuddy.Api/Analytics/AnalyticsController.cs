using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PowerBuddy.Api.Auth;

namespace PowerBuddy.Api.Analytics;

// Athletes read their own numbers. Coaches pass ?athleteId= to read the athlete's numbers.
[ApiController]
[Route("api/analytics")]
[Authorize]
public sealed class AnalyticsController(IAnalyticsService analytics) : ControllerBase
{
    [HttpGet("weekly-volume")]
    public async Task<IActionResult> WeeklyVolume([FromQuery] Guid? athleteId, CancellationToken ct) =>
        Ok(await analytics.WeeklyVolumeAsync(Caller.From(User), athleteId, ct));

    [HttpGet("block-volume")]
    public async Task<IActionResult> BlockVolume([FromQuery] Guid? athleteId, CancellationToken ct) =>
        Ok(await analytics.BlockVolumeAsync(Caller.From(User), athleteId, ct));

    [HttpGet("exercise-history")]
    public async Task<IActionResult> ExerciseHistory([FromQuery, Required] string exercise, [FromQuery] Guid? athleteId, CancellationToken ct) =>
        Ok(await analytics.ExerciseHistoryAsync(Caller.From(User), exercise, athleteId, ct));

    [HttpGet("personal-records")]
    public async Task<IActionResult> PersonalRecords([FromQuery] Guid? athleteId, CancellationToken ct) =>
        Ok(await analytics.PersonalRecordsAsync(Caller.From(User), athleteId, ct));

    [HttpGet("estimated-1rm")]
    public async Task<IActionResult> OneRepMaxEstimates([FromQuery, Required] string exercise, [FromQuery] Guid? athleteId, CancellationToken ct) =>
        Ok(await analytics.OneRepMaxEstimatesAsync(Caller.From(User), exercise, athleteId, ct));

    // Block (sheet) -> week -> exercise, one row per exercise per session.
    [HttpGet("trends")]
    public async Task<IActionResult> Trends([FromQuery] Guid? athleteId, CancellationToken ct) =>
        Ok(await analytics.ExerciseTrendsAsync(Caller.From(User), athleteId, ct));

    [HttpGet("sessions/{sessionId:guid}/comparison")]
    public async Task<IActionResult> SessionComparison(Guid sessionId, CancellationToken ct) =>
        Ok(await analytics.SessionComparisonAsync(Caller.From(User), sessionId, ct));
}
