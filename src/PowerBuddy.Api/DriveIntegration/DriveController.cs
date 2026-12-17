using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using PowerBuddy.Api.Auth;
using PowerBuddy.Api.Persistence;

namespace PowerBuddy.Api.DriveIntegration;

// One coach connects one Google account, then selects a workbook for each athlete.
[ApiController]
[Route("api/drive")]
[Authorize(Policy = Roles.Coach)]
public sealed class DriveController(IDriveSyncService drive) : ControllerBase
{
    // Starts Google consent. Google returns to DriveAuth.CallbackPath, which then redirects to Connected.
    [HttpGet("connect")]
    public IActionResult Connect([FromServices] IConfiguration config)
    {
        if (string.IsNullOrEmpty(config["Google:ClientId"]))
            return Problem("Google Drive is not configured on this server.", statusCode: StatusCodes.Status503ServiceUnavailable);
        return Challenge(new AuthenticationProperties { RedirectUri = "/api/drive/connected" }, DriveAuth.Scheme);
    }

    // Reads the Google result from the temporary external cookie, stores the encrypted token, and clears the cookie.
    [HttpGet("connected")]
    public async Task<IActionResult> Connected(CancellationToken ct)
    {
        var result = await HttpContext.AuthenticateAsync(IdentityConstants.ExternalScheme);
        await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
        await drive.ConnectAsync(
            Caller.From(User),
            result.Principal?.FindFirstValue(ClaimTypes.NameIdentifier),
            result.Properties?.GetTokenValue("refresh_token"),
            ct);
        return Ok(new { connected = true });
    }

    [HttpPost("file")]
    public async Task<IActionResult> SelectFile([FromBody] SelectFileRequest request, CancellationToken ct) =>
        Ok(await drive.SelectFileAsync(Caller.From(User), request.AthleteId, request.GoogleFileId, ct));

    [HttpPost("sync")]
    public async Task<IActionResult> Sync([Required, FromQuery] Guid athleteId, CancellationToken ct) =>
        Ok(await drive.SyncAsync(Caller.From(User), athleteId, SyncTrigger.Manual, ct));

    [HttpGet("status")]
    public async Task<IActionResult> Status([Required, FromQuery] Guid athleteId, CancellationToken ct) =>
        Ok(await drive.GetStatusAsync(Caller.From(User), athleteId, ct));

    [HttpGet("sync-runs")]
    public async Task<IActionResult> SyncRuns([Required, FromQuery] Guid athleteId, CancellationToken ct) =>
        Ok(await drive.ListSyncRunsAsync(Caller.From(User), athleteId, ct));
}
