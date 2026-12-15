using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace PowerBuddy.Api.Auth;

[ApiController]
[Route("api")]
public sealed class AuthController(SignInManager<AppUser> signIn, UserManager<AppUser> users) : ControllerBase
{
    // Clients fetch this first and send it back in X-CSRF-TOKEN on every unsafe request.
    [HttpGet("auth/csrf")]
    public IActionResult Csrf([FromServices] IAntiforgery antiforgery) =>
        Ok(new { token = antiforgery.GetAndStoreTokens(HttpContext).RequestToken });

    [HttpPost("auth/login")]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        var result = await signIn.PasswordSignInAsync(request.Email, request.Password, isPersistent: false, lockoutOnFailure: true);
        // One generic answer for every failure, so the response does not reveal which accounts exist.
        if (!result.Succeeded) return Unauthorized();

        var user = await users.FindByEmailAsync(request.Email);
        return Ok(await ToMe(user!));
    }

    [HttpPost("auth/logout")]
    [Authorize]
    public async Task<IActionResult> Logout()
    {
        await signIn.SignOutAsync();
        return NoContent();
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<IActionResult> Me()
    {
        var user = await users.GetUserAsync(User);
        return user is null ? Unauthorized() : Ok(await ToMe(user));
    }

    private async Task<MeResponse> ToMe(AppUser user) =>
        new(user.Id, user.Email!, user.DisplayName, await users.GetRolesAsync(user));
}

public sealed record LoginRequest(
    [Required, EmailAddress, StringLength(320)] string Email,
    [Required, StringLength(256)] string Password);

public sealed record MeResponse(Guid Id, string Email, string DisplayName, IList<string> Roles);
