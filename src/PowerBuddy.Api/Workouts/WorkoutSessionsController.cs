using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PowerBuddy.Api.Auth;

namespace PowerBuddy.Api.Workouts;

// The athlete records their own attempts. Coaches can only read them, through the review endpoint.
[ApiController]
[Route("api")]
public sealed class WorkoutSessionsController(IWorkoutService workouts) : ControllerBase
{
    [HttpPost("workout-sessions")]
    [Authorize(Policy = Roles.Athlete)]
    public async Task<IActionResult> Create(CreateSessionRequest request, CancellationToken ct)
    {
        var result = await workouts.CreateSessionAsync(Caller.From(User), request, ct);
        return result.Created
            ? CreatedAtAction(nameof(Get), new { id = result.Detail.Session.Id }, result.Detail)
            : Ok(result.Detail);
    }

    [HttpGet("workout-sessions")]
    [Authorize(Policy = Roles.Athlete)]
    public async Task<IActionResult> List(CancellationToken ct) =>
        Ok(await workouts.ListOwnSessionsAsync(Caller.From(User), ct));

    [HttpGet("workout-sessions/{id:guid}")]
    [Authorize]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct) =>
        Ok(await workouts.GetSessionAsync(Caller.From(User), id, ct));

    [HttpPut("workout-sessions/{id:guid}")]
    [Authorize(Policy = Roles.Athlete)]
    public async Task<IActionResult> Update(Guid id, UpdateSessionRequest request, CancellationToken ct) =>
        Ok(await workouts.UpdateSessionAsync(Caller.From(User), id, request, ct));

    [HttpPost("workout-sessions/{id:guid}/complete")]
    [Authorize(Policy = Roles.Athlete)]
    public async Task<IActionResult> Complete(Guid id, CancellationToken ct) =>
        Ok(await workouts.CompleteSessionAsync(Caller.From(User), id, ct));

    [HttpPost("performed-sets")]
    [Authorize(Policy = Roles.Athlete)]
    public async Task<IActionResult> UpsertSet(CreatePerformedSetRequest request, CancellationToken ct)
    {
        var result = await workouts.UpsertSetAsync(Caller.From(User), request, ct);
        return result.Created
            ? CreatedAtAction(nameof(GetSet), new { id = result.Set.Id }, result.Set)
            : Ok(result.Set);
    }

    [HttpPut("performed-sets/{id:guid}")]
    [Authorize(Policy = Roles.Athlete)]
    public async Task<IActionResult> UpdateSet(Guid id, UpdatePerformedSetRequest request, CancellationToken ct) =>
        Ok(await workouts.UpdateSetAsync(Caller.From(User), id, request, ct));

    [HttpGet("performed-sets/{id:guid}")]
    [Authorize(Policy = Roles.Athlete)]
    public async Task<IActionResult> GetSet(Guid id, CancellationToken ct) =>
        Ok(await workouts.GetSetAsync(Caller.From(User), id, ct));

    // Coach review: every athlete's sessions, read-only. Newest first.
    [HttpGet("coach/workout-sessions")]
    [Authorize(Policy = Roles.Coach)]
    public async Task<IActionResult> CoachReview(CancellationToken ct) =>
        Ok(await workouts.ListAllSessionsAsync(ct));
}
