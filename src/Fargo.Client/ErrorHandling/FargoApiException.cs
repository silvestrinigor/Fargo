namespace Fargo.Client.ErrorHandling;

/// <summary>
/// An HTTP error response from the Fargo API, with its status code and parsed problem details.
/// </summary>
public class FargoApiException : Exception
{
    public FargoApiException(
        int statusCode,
        FargoProblemDetails? problem,
        string message)
        : base(message)
    {
        StatusCode = statusCode;
        Problem = problem;
    }

    public int StatusCode { get; }

    public FargoProblemDetails? Problem { get; }
}

/// <summary>
/// Thrown when the API responds with HTTP 401 (Unauthorized).
/// </summary>
public sealed class UnauthorizedApiException : FargoApiException
{
    public UnauthorizedApiException(FargoProblemDetails? problem, string message)
        : base(401, problem, message)
    {
    }
}

/// <summary>
/// Thrown when the API responds with HTTP 403 (Forbidden).
/// </summary>
public sealed class ForbiddenApiException : FargoApiException
{
    public ForbiddenApiException(FargoProblemDetails? problem, string message)
        : base(403, problem, message)
    {
    }
}

/// <summary>
/// Thrown when the API responds with HTTP 400 (Bad Request). Field-level validation errors are
/// available from <see cref="FargoProblemDetails.GetValidationErrors"/>.
/// </summary>
public sealed class BadRequestApiException : FargoApiException
{
    public BadRequestApiException(FargoProblemDetails? problem, string message)
        : base(400, problem, message)
    {
    }
}

/// <summary>
/// Thrown when the API responds with HTTP 404 (Not Found).
/// </summary>
public sealed class NotFoundApiException : FargoApiException
{
    public NotFoundApiException(FargoProblemDetails? problem, string message)
        : base(404, problem, message)
    {
    }
}

/// <summary>
/// Thrown when the API responds with HTTP 409 (Conflict), for example a value that must be unique is
/// already in use or the entity was changed by another request.
/// </summary>
public sealed class ConflictApiException : FargoApiException
{
    public ConflictApiException(FargoProblemDetails? problem, string message, TimeSpan? retryAfter = null)
        : base(409, problem, message)
    {
        RetryAfter = retryAfter;
    }

    /// <summary>
    /// How long the server asks to wait before retrying, when it says so. It does for a request that raced
    /// another with the same idempotency key.
    /// </summary>
    public TimeSpan? RetryAfter { get; }
}

/// <summary>
/// Thrown when the API responds with HTTP 422 (Unprocessable Content), for example an idempotency key
/// reused for a different request.
/// </summary>
public sealed class UnprocessableEntityApiException : FargoApiException
{
    public UnprocessableEntityApiException(FargoProblemDetails? problem, string message)
        : base(422, problem, message)
    {
    }
}

/// <summary>
/// Thrown when the API responds with HTTP 429 (Too Many Requests).
/// </summary>
public sealed class TooManyRequestsApiException : FargoApiException
{
    public TooManyRequestsApiException(FargoProblemDetails? problem, string message, TimeSpan? retryAfter)
        : base(429, problem, message)
    {
        RetryAfter = retryAfter;
    }

    /// <summary>
    /// How long to wait before retrying, from the <c>Retry-After</c> header. <c>null</c> when the server did
    /// not send it.
    /// </summary>
    public TimeSpan? RetryAfter { get; }
}
