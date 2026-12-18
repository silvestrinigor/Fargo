using Fargo.Core.Common;
using Fargo.RestApi.Hosting;
using Microsoft.AspNetCore.Mvc;

namespace Fargo.RestApi.ExceptionHandlers;

internal static class ProblemDetailsWriter
{
    /// <summary>
    /// Writes <paramref name="problem"/> for the given exception. It adds the error type when there is one, and always
    /// an error code: <paramref name="code"/>, or the generic code of the error type. The instance and trace id are
    /// added for every problem by <see cref="ProblemDetailsExtensions.AddFargoProblemDetails"/>.
    /// </summary>
    public static ValueTask WriteAsync(
        IProblemDetailsService problemDetailsService,
        HttpContext httpContext,
        Exception exception,
        ProblemDetails problem,
        FargoErrorType? errorType = null,
        string? code = null,
        IReadOnlyDictionary<string, object?>? parameters = null)
    {
        httpContext.Response.StatusCode = problem.Status ?? StatusCodes.Status400BadRequest;

        if (errorType is not null)
        {
            problem.Extensions[ProblemDetailsExtensionNames.ErrorType] = errorType;
        }

        problem.Extensions[ProblemDetailsExtensionNames.ErrorCode] = code ?? FargoErrorCodes.ForErrorType(errorType);

        if (parameters is { Count: > 0 })
        {
            problem.Extensions[ProblemDetailsExtensionNames.Parameters] = parameters;
        }

        return problemDetailsService.WriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception,
        });
    }
}
