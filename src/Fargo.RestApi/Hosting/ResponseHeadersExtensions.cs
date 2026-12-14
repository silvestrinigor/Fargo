using System.Diagnostics;
using System.Globalization;

namespace Fargo.RestApi.Hosting;

/// <summary>
/// The response headers every API response carries, and the helpers that set the ones endpoints and handlers
/// write themselves.
/// </summary>
public static class ResponseHeadersExtensions
{
    /// <summary>
    /// Carries the trace id of the request, the same value as <c>traceId</c> in a problem details body, so a
    /// caller can quote it when reporting an issue.
    /// </summary>
    public const string RequestIdHeaderName = "X-Request-Id";

    /// <summary>
    /// Adds the request id, <c>X-Content-Type-Options: nosniff</c> and, unless the endpoint sets its own,
    /// <c>Cache-Control: no-store</c>. Run first, so the headers also reach responses written by the exception
    /// handler and the status code pages.
    /// </summary>
    /// <remarks>
    /// The headers are added when the response starts instead of up front, because the exception handler
    /// clears the response headers before it writes the error. The request id is read from the request
    /// activity here, since the activity is not current again when the response starts. A request id sent by
    /// the caller is not echoed: the server always issues its own.
    /// </remarks>
    public static IApplicationBuilder UseFargoResponseHeaders(this IApplicationBuilder app)
        => app.Use((context, next) =>
        {
            var requestId = GetRequestId(context);

            context.Response.OnStarting(() =>
            {
                var headers = context.Response.Headers;

                headers[RequestIdHeaderName] = requestId;
                headers.XContentTypeOptions = "nosniff";

                if (!headers.ContainsKey("Cache-Control"))
                {
                    headers.CacheControl = "no-store";
                }

                return Task.CompletedTask;
            });

            return next(context);
        });

    /// <summary>
    /// The identifier of the current request: the W3C trace id when the request is traced, so it matches the
    /// logs and traces, otherwise the ASP.NET Core trace identifier.
    /// </summary>
    public static string GetRequestId(this HttpContext context)
        => Activity.Current is { } activity && activity.IdFormat == ActivityIdFormat.W3C
            ? activity.TraceId.ToString()
            : context.TraceIdentifier;

    /// <summary>
    /// Sets <c>Retry-After</c> as whole seconds, rounded up so a client that waits that long is never early.
    /// </summary>
    public static void SetRetryAfter(this HttpResponse response, TimeSpan delay)
    {
        var seconds = (int)Math.Ceiling(Math.Max(delay.TotalSeconds, 0));

        response.Headers.RetryAfter = seconds.ToString(NumberFormatInfo.InvariantInfo);
    }
}
