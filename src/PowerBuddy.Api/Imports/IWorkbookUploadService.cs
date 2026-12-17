using PowerBuddy.Api.Auth;

namespace PowerBuddy.Api.Imports;

public interface IWorkbookUploadService
{
    Task<ImportOutcome> UploadAsync(Caller coach, Guid athleteId, Stream workbook, CancellationToken ct);
    Task<ImportOutcome> ConfirmAsync(Caller coach, Guid athleteId, Guid previewToken, CancellationToken ct);
    Task<IList<ImportRunResponse>> ListRunsAsync(CancellationToken ct);
    Task<ImportPreview> PreviewAsync(Caller coach, Stream workbook, CancellationToken ct);
}
