using System.Runtime.CompilerServices;
using Microsoft.Extensions.Logging;

namespace PowerBuddy.Api.Common;

// Every service operation runs through here: the call is logged by ServiceName and MethodName,
// and an unexpected failure is logged with its stack trace before it is rethrown.
public static class ServiceCall
{
    public static async Task<T> RunAsync<T>(ILogger log, string serviceName, Func<Task<T>> action, [CallerMemberName] string methodName = "")
    {
        log.LogInformation("{ServiceName}.{MethodName} called", serviceName, methodName);
        try
        {
            return await action();
        }
        catch (AppException ex)
        {
            log.LogInformation("{ServiceName}.{MethodName} rejected: {Reason}", serviceName, methodName, ex.Message);
            throw;
        }
        catch (Exception ex)
        {
            log.LogError(ex, "{ServiceName}.{MethodName} failed", serviceName, methodName);
            throw;
        }
    }

    public static Task ExecuteAsync(ILogger log, string serviceName, Func<Task> action, [CallerMemberName] string methodName = "") =>
        RunAsync(log, serviceName, async () => { await action(); return true; }, methodName);
}
