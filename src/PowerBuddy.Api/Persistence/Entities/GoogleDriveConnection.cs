namespace PowerBuddy.Api.Persistence;

public sealed class GoogleDriveConnection
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public required string GoogleSubjectId { get; set; }
    // Encrypted with ASP.NET Core Data Protection; never returned to the browser.
    public required string EncryptedRefreshToken { get; set; }
    public required string GrantedScopes { get; set; }
    public DateTimeOffset ConnectedAt { get; set; }
    public DateTimeOffset? LastValidatedAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
}
