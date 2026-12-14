namespace Fargo.RestApi.Endpoints;

/// <summary>
/// The HTTP side of idempotency keys: the request header, the replay marker on the response, and the
/// documented error responses.
/// </summary>
internal static class IdempotencyEndpoints
{
    public const string KeyHeaderName = "Idempotency-Key";

    public const string ReplayedHeaderName = "Idempotency-Replayed";

    /// <summary>
    /// Documents the errors specific to idempotent requests. The 400 is declared once for every endpoint.
    /// </summary>
    public static RouteHandlerBuilder ProducesIdempotencyErrors(this RouteHandlerBuilder builder)
        => builder
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
}
