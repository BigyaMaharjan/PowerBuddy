namespace PowerBuddy.Api.Common;

// An expected outcome a service reports to its caller (not a server fault). AppExceptionHandler maps it to the status code.
public sealed class AppException(int statusCode, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;

    // The same answer for "not yours" and "does not exist", so a response never confirms another athlete's record.
    public static AppException NotFound() => new(StatusCodes.Status404NotFound, "Not found.");
    public static AppException Conflict(string message) => new(StatusCodes.Status409Conflict, message);
    public static AppException BadRequest(string message) => new(StatusCodes.Status400BadRequest, message);
}
