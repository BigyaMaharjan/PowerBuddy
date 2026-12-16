using PowerBuddy.Api.Auth;

namespace PowerBuddy.Api.Imports;

public interface IWorkbookUploadService
{
    Task<ImportOutcome> UploadAsync(Caller coach, Guid athleteId, Stream workbook, CancellationToken ct);
    Task<IList<ImportRunResponse>> ListRunsAsync(CancellationToken ct);
    Task<ImportPreview> PreviewAsync(Stream workbook, CancellationToken ct);
}
