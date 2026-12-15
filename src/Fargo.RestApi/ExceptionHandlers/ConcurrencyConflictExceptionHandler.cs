using Fargo.Application.Idempotency;
using Fargo.Core.Common;
using Fargo.RestApi.Hosting;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Fargo.RestApi.ExceptionHandlers;

/// <summary>
/// Turns a <see cref="DbUpdateConcurrencyException"/> (the <c>xmin</c> concurrency token no longer matches)
/// into a 409 Conflict instead of a 500, because it is recoverable: re-read and retry. Registered ahead of
/// the generic Fargo handlers so it matches first.
/// </summary>
public sealed class ConcurrencyConflictExceptionHandler(
    IProblemDetailsService problemDetailsService) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is not DbUpdateConcurrencyException concurrency)
        {
            return false;
        }

        // Two requests with the same idempotency key raced to reuse an expired record, and the other one renewed
        // it first. Retrying returns its result, so tell the client to retry shortly, as for the insert race.
        var isIdempotencyRace = concurrency.Entries.Any(entry => entry.Entity is IdempotencyRecord);

        if (isIdempotencyRace)
        {
            httpContext.Response.SetRetryAfter(TimeSpan.FromSeconds(1));
        }

        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status409Conflict,
            Title = "Concurrency conflict.",
            Detail = isIdempotencyRace
                ? "Another request with the same idempotency key is being processed or has just completed. " +
                  "Retry the request to receive its result."
                : "The resource was modified by another request. " +
                  "Re-read the current state and retry the operation.",
        };

        await ProblemDetailsWriter.WriteAsync(
            problemDetailsService, httpContext, exception, problem, FargoErrorType.Conflict, FargoErrorCodes.Concurrency);

        return true;
    }
}
