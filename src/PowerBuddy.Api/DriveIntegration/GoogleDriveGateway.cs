using System.Net;
using Google;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Auth.OAuth2.Flows;
using Google.Apis.Auth.OAuth2.Responses;
using Google.Apis.Drive.v3;
using Google.Apis.Services;

namespace PowerBuddy.Api.DriveIntegration;

// The only class that talks to Google. Refresh tokens arrive already decrypted and never leave the server.
public sealed class GoogleDriveGateway(IConfiguration config) : IDriveGateway
{
    public async Task<DriveFileInfo> GetFileAsync(string refreshToken, string googleFileId, CancellationToken ct)
    {
        var request = Client(refreshToken).Files.Get(googleFileId);
        request.Fields = "name,mimeType,modifiedTime,headRevisionId";
        try
        {
            var file = await request.ExecuteAsync(ct);
            return new DriveFileInfo(file.Name, file.MimeType, file.ModifiedTimeDateTimeOffset, file.HeadRevisionId);
        }
        catch (Exception ex) when (Translate(ex, googleFileId) is { } translated)
        {
            throw translated;
        }
    }

    public async Task DownloadAsync(string refreshToken, string googleFileId, Stream target, CancellationToken ct)
    {
        try
        {
            await Client(refreshToken).Files.Get(googleFileId).DownloadAsync(target, ct);
        }
        catch (Exception ex) when (Translate(ex, googleFileId) is { } translated)
        {
            throw translated;
        }
    }

    private DriveService Client(string refreshToken)
    {
        var flow = new GoogleAuthorizationCodeFlow(new GoogleAuthorizationCodeFlow.Initializer
        {
            ClientSecrets = new ClientSecrets { ClientId = config["Google:ClientId"], ClientSecret = config["Google:ClientSecret"] },
        });
        var credential = new UserCredential(flow, "coach", new TokenResponse { RefreshToken = refreshToken });
        return new DriveService(new BaseClientService.Initializer { HttpClientInitializer = credential, ApplicationName = "Power Buddy" });
    }

    // Returns the domain exception for a Google failure we handle, or null to let the original exception through (rate limits, outages).
    private static Exception? Translate(Exception ex, string googleFileId) => ex switch
    {
        GoogleApiException { HttpStatusCode: HttpStatusCode.NotFound } =>
            new DriveFileMissingException($"Drive file {googleFileId} is missing or not shared with this account."),
        GoogleApiException { HttpStatusCode: HttpStatusCode.Unauthorized } =>
            new DriveAccessRevokedException("Google rejected the stored access."),
        TokenResponseException { Error.Error: "invalid_grant" } =>
            new DriveAccessRevokedException("Google refresh token is no longer valid."),
        _ => null,
    };
}
