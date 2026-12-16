using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PowerBuddy.Api.Auth;

namespace PowerBuddy.Api.Athletes;

[ApiController]
[Route("api/athletes")]
[Authorize(Policy = Roles.Coach)]
public sealed class AthletesController(IAthleteService athletes) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) => Ok(await athletes.ListAsync(ct));

    [HttpPost]
    public async Task<IActionResult> Create(CreateAthleteRequest request, CancellationToken ct)
    {
        var athlete = await athletes.CreateAsync(Caller.From(User), request, ct);
        return CreatedAtAction(nameof(List), new { id = athlete.Id }, athlete);
    }
}
