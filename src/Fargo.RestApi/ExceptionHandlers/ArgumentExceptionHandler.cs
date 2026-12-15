using Fargo.Core.Common;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Fargo.RestApi.ExceptionHandlers;

/// <summary>
/// Maps argument validation failures raised by the domain (for example a non-positive dimension) to a 400 response.
/// A <see cref="ArgumentNullException"/> is a programming error and keeps the 500 response.
/// </summary>
public sealed class ArgumentExceptionHandler(
    IProblemDetailsService problemDetailsService)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is not ArgumentException argumentException || exception is ArgumentNullException)
        {
            return false;
        }

        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "Invalid value.",
            Detail = argumentException.Message,
        };

        if (argumentException.ParamName is { } paramName)
        {
            problem.Extensions["parameter"] = paramName;
        }

        await ProblemDetailsWriter.WriteAsync(
            problemDetailsService, httpContext, exception, problem, code: FargoErrorCodes.ValueInvalid);

        return true;
    }
}

