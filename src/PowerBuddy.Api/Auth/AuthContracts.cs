using System.ComponentModel.DataAnnotations;

namespace PowerBuddy.Api.Auth;

public sealed record LoginRequest(
    [Required, EmailAddress, StringLength(320)] string Email,
    [Required, StringLength(256)] string Password);

public sealed record MeResponse(Guid Id, string Email, string DisplayName, IList<string> Roles);
