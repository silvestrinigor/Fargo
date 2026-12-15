namespace Fargo.RestApi.Hosting;

/// <summary>
/// The names of the extension members the API adds to a problem details body. Every error response carries
/// <see cref="TraceId"/>, whoever wrote it; the others appear where they apply.
/// </summary>
public static class ProblemDetailsExtensionNames
{
    public const string TraceId = "traceId";

    public const string ErrorType = "errorType";

    /// <summary>The stable code a client words the error by (<c>FargoErrorCodes</c>). Every error response has one.</summary>
    public const string ErrorCode = "errorCode";

    /// <summary>The values the error reports with its code, by name.</summary>
    public const string Parameters = "parameters";

    /// <summary>For an invalid request body, one entry per invalid field: its name, code and parameters.</summary>
    public const string ErrorDetails = "errorDetails";

    public const string ActorGuid = "actorGuid";

    public const string ActorType = "actorType";

    public const string ActionType = "actionType";

    public const string EntityGuid = "entityGuid";

    public const string EntityType = "entityType";

    public const string UserGuid = "userGuid";

    public const string RetryAfter = "retryAfter";
}

public static class ProblemDetailsExtensions
{
    /// <summary>
    /// Registers problem details with the members every error response shares, so a response written by an
    /// exception handler, the rate limiter or the status code pages has the same shape.
    /// </summary>
    public static IServiceCollection AddFargoProblemDetails(this IServiceCollection services)
        => services.AddProblemDetails(options =>
            options.CustomizeProblemDetails = context =>
            {
                var problem = context.ProblemDetails;

                problem.Instance ??= context.HttpContext.Request.Path;
                problem.Extensions[ProblemDetailsExtensionNames.TraceId] = context.HttpContext.GetRequestId();
            });
}
