using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PowerBuddy.Api.Auth;

namespace PowerBuddy.Api.Imports;

[ApiController]
[Route("api/imports")]
[Authorize(Policy = Roles.Coach)]
public sealed class ImportsController(IWorkbookUploadService uploads) : ControllerBase
{
    [HttpPost("upload")]
    [RequestSizeLimit(ImportService.MaxWorkbookBytes + 1024 * 1024)]
    public async Task<IActionResult> Upload([Required] IFormFile file, [FromQuery] Guid athleteId, CancellationToken ct)
    {
        if (!file.FileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
            return Problem("Only .xlsx workbooks are accepted.", statusCode: StatusCodes.Status400BadRequest);

        await using var stream = file.OpenReadStream();
        return Ok(await uploads.UploadAsync(Caller.From(User), athleteId, stream, ct));
    }

    // Shows what an upload would do, without activating anything. Upload the same file to activate it.
    [HttpPost("preview")]
    [RequestSizeLimit(ImportService.MaxWorkbookBytes + 1024 * 1024)]
    public async Task<IActionResult> Preview([Required] IFormFile file, CancellationToken ct)
    {
        if (!file.FileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
            return Problem("Only .xlsx workbooks are accepted.", statusCode: StatusCodes.Status400BadRequest);

        await using var stream = file.OpenReadStream();
        return Ok(await uploads.PreviewAsync(stream, ct));
    }

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) => Ok(await uploads.ListRunsAsync(ct));
}
