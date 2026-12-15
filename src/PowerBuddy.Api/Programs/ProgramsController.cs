using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PowerBuddy.Api.Auth;

namespace PowerBuddy.Api.Programs;

// Read-only. Programs only change through the import pipeline, never through the API.
[ApiController]
[Authorize]
[Route("api")]
public sealed class ProgramsController(IProgramService programs) : ControllerBase
{
    [HttpGet("programs/active")]
    public async Task<IActionResult> Active(CancellationToken ct) =>
        Ok(await programs.ListActiveAsync(Caller.From(User), ct));

    [HttpGet("programs/{programId:guid}/versions")]
    public async Task<IActionResult> Versions(Guid programId, CancellationToken ct) =>
        Ok(await programs.ListVersionsAsync(Caller.From(User), programId, ct));

    [HttpGet("program-versions/{versionId:guid}")]
    public async Task<IActionResult> Version(Guid versionId, CancellationToken ct) =>
        Ok(await programs.GetVersionAsync(Caller.From(User), versionId, ct));

    [HttpGet("training-days/{trainingDayId:guid}")]
    public async Task<IActionResult> Day(Guid trainingDayId, CancellationToken ct) =>
        Ok(await programs.GetDayAsync(Caller.From(User), trainingDayId, ct));
}
