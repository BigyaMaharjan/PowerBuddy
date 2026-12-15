using Microsoft.AspNetCore.Diagnostics;

namespace PowerBuddy.Api.Common;

// Expected AppExceptions become their HTTP status. Anything else falls through to the generic 500 ProblemDetails.
public sealed class AppExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not AppException app) return false;
        await Results.Problem(detail: app.Message, statusCode: app.StatusCode).ExecuteAsync(httpContext);
        return true;
    }
}
