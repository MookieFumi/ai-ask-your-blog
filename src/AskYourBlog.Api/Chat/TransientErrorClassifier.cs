using System.ClientModel;
using System.Net;

namespace AskYourBlog.Api.Chat;

// Decides whether a provider failure justifies trying the next provider.
// 429, 5xx and timeouts do; a bad request (400) and caller cancellation do not. Configuration errors are separate.
// The exception types thrown by each client are NOT verified against real 429/5xx responses.
public static class TransientErrorClassifier
{
    // 401, 403 and 404 mean this provider is misconfigured (wrong key, no access, model not found).
    // Another provider can still answer, but the problem must be visible in the logs.
    public static bool IsProviderConfigurationError(Exception exception)
    {
        var status = exception switch
        {
            ClientResultException c => c.Status,
            HttpRequestException h => (int?)h.StatusCode ?? 0,
            _ => 0
        };

        return status is 401 or 403 or 404;
    }

    public static bool IsTransient(Exception exception, CancellationToken caller)
    {
        return exception switch
        {
            ClientResultException c => c.Status == 429 || c.Status >= 500,
            HttpRequestException h => h.StatusCode is null
                || h.StatusCode == HttpStatusCode.TooManyRequests
                || (int)h.StatusCode >= 500,
            TimeoutException => true,
            OperationCanceledException => !caller.IsCancellationRequested,
            _ => false
        };
    }
}