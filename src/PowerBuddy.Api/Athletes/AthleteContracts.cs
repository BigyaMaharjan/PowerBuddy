using System.ComponentModel.DataAnnotations;

namespace PowerBuddy.Api.Athletes;

public sealed record CreateAthleteRequest(
    [Required, EmailAddress, StringLength(256)] string Email,
    [Required, StringLength(100, MinimumLength = 1)] string DisplayName,
    [Required, StringLength(256)] string Password);

public sealed record AthleteResponse(Guid Id, string Email, string DisplayName, DateTimeOffset CreatedAt);
