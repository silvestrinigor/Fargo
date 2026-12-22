using System.Net;
using System.Text.Json;

namespace Fargo.Client.ErrorHandling;

/// <summary>
/// Converts non-success responses into typed <see cref="FargoApiException"/>s: 400, 401, 403, 404, 409,
/// 422 and 429 have dedicated types and any other error status gets the generic one. The message is taken
/// from the server: the problem details' detail (prefixed by its title when present), the title alone, or
/// a factual status line when the response carries no problem body. It adds no guidance of its own, so a
/// consumer composes any guidance from the exception type and <see cref="FargoProblemDetails"/>.
/// </summary>
public sealed class ProblemDetailsHandler : DelegatingHandler
{
    // Case-sensitive on purpose: the members carry their JSON names, and a case-insensitive match would bind the
    // "errorCode" extension to the ignored ErrorCode property and drop it instead of keeping it in Extensions.
    private static readonly JsonSerializerOptions JsonOptions = new();

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var response = await base.SendAsync(request, cancellationToken)
            .ConfigureAwait(false);

        if (response.IsSuccessStatusCode)
        {
            return response;
        }

        var status = (int)response.StatusCode;

        var problem = await TryReadProblemDetailsAsync(response, cancellationToken)
            .ConfigureAwait(false);

        var message = BuildMessage(problem, response);

        throw response.StatusCode switch
        {
            HttpStatusCode.BadRequest => new BadRequestApiException(problem, message),
            HttpStatusCode.Unauthorized => new UnauthorizedApiException(problem, message),
            HttpStatusCode.Forbidden => new ForbiddenApiException(problem, message),
            HttpStatusCode.NotFound => new NotFoundApiException(problem, message),
            HttpStatusCode.Conflict => new ConflictApiException(problem, message, ReadRetryAfter(response)),
            HttpStatusCode.UnprocessableEntity => new UnprocessableEntityApiException(problem, message),
            HttpStatusCode.TooManyRequests => new TooManyRequestsApiException(problem, message, ReadRetryAfter(response)),
            _ => new FargoApiException(status, problem, message),
        };
    }

    /// <summary>
    /// Reads the <c>Retry-After</c> header, which is either a number of seconds or an HTTP date. A date in
    /// the past gives zero. Returns <c>null</c> when the header is absent.
    /// </summary>
    internal static TimeSpan? ReadRetryAfter(HttpResponseMessage response, TimeProvider? timeProvider = null)
    {
        var retryAfter = response.Headers.RetryAfter;

        if (retryAfter is null)
        {
            return null;
        }

        if (retryAfter.Delta is { } delta)
        {
            return delta;
        }

        if (retryAfter.Date is { } date)
        {
            var wait = date - (timeProvider ?? TimeProvider.System).GetUtcNow();

            return wait > TimeSpan.Zero ? wait : TimeSpan.Zero;
        }

        return null;
    }

    private static async Task<FargoProblemDetails?> TryReadProblemDetailsAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        if (response.Content is null)
        {
            return null;
        }

        var mediaType = response.Content.Headers.ContentType?.MediaType;

        if (mediaType is not ("application/problem+json" or "application/json"))
        {
            return null;
        }

        try
        {
            await using var stream = await response.Content
                .ReadAsStreamAsync(cancellationToken)
                .ConfigureAwait(false);

            if (stream.CanSeek && stream.Length == 0)
            {
                return null;
            }

            return await JsonSerializer
                .DeserializeAsync<FargoProblemDetails>(
                    stream,
                    JsonOptions,
                    cancellationToken)
                .ConfigureAwait(false);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    // The message mirrors the server's response and invents nothing: the detail (prefixed by the title when
    // the server sent both), the title alone, or a factual "<status> <reason>" line when there is no problem
    // body. Actionable guidance is the consumer's job, keyed on the exception type and the problem details.
    private static string BuildMessage(FargoProblemDetails? problem, HttpResponseMessage response)
    {
        var hasTitle = !string.IsNullOrWhiteSpace(problem?.Title);
        var hasDetail = !string.IsNullOrWhiteSpace(problem?.Detail);

        if (hasDetail)
        {
            return hasTitle ? $"{problem!.Title} {problem.Detail}" : problem!.Detail!;
        }

        if (hasTitle)
        {
            return problem!.Title!;
        }

        var status = (int)response.StatusCode;
        var reason = response.ReasonPhrase;

        return string.IsNullOrWhiteSpace(reason) ? status.ToString() : $"{status} {reason}";
    }
}
