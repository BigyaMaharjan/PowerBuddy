using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using PowerBuddy.Api.Auth;

namespace PowerBuddy.Api.DriveIntegration;

[ApiController]
[Route("api/drive")]
[Authorize(Policy = Roles.Coach)]
public sealed class DriveController(IDriveSyncService drive) : ControllerBase
{
    // Starts Google consent. Google returns to DriveAuth.CallbackPath, which then redirects to Connected.
    [HttpGet("connect")]
    public IActionResult Connect() =>
        Challenge(new AuthenticationProperties { RedirectUri = "/api/drive/connected" }, DriveAuth.Scheme);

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
        Ok(await drive.SelectFileAsync(Caller.From(User), request.GoogleFileId, ct));

    [HttpPost("sync")]
    public async Task<IActionResult> Sync(CancellationToken ct) =>
        Ok(await drive.SyncAsync(Caller.From(User), ct));

    [HttpGet("status")]
    public async Task<IActionResult> Status(CancellationToken ct) =>
        Ok(await drive.GetStatusAsync(Caller.From(User), ct));

    [HttpGet("sync-runs")]
    public async Task<IActionResult> SyncRuns(CancellationToken ct) =>
        Ok(await drive.ListSyncRunsAsync(Caller.From(User), ct));
}
