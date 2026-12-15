using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace PowerBuddy.Api.Auth;

// HTTP only: reads the request, calls AuthService, maps the answer to a status code.
[ApiController]
[Route("api")]
public sealed class AuthController(IAuthService auth) : ControllerBase
{
    // Clients fetch this first and send it back in X-CSRF-TOKEN on every unsafe request.
    [HttpGet("auth/csrf")]
    public IActionResult Csrf([FromServices] IAntiforgery antiforgery) =>
        Ok(new { token = antiforgery.GetAndStoreTokens(HttpContext).RequestToken });

    [HttpPost("auth/login")]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        var me = await auth.LoginAsync(request);
        return me is null ? Unauthorized() : Ok(me);
    }

    [HttpPost("auth/logout")]
    [Authorize]
    public async Task<IActionResult> Logout()
    {
        await auth.LogoutAsync();
        return NoContent();
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<IActionResult> Me()
    {
        var me = await auth.MeAsync(User.Id());
        return me is null ? Unauthorized() : Ok(me);
    }
}
