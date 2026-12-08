using Fargo.RestApi.Hosting;
using Fargo.Core.Common;
using Microsoft.AspNetCore.Mvc;

namespace Fargo.RestApi.ExceptionHandlers;

internal static class ProblemDetailsWriter
{
    /// <summary>
    /// Writes <paramref name="problem"/> for the given exception and, when the exception carries a
    /// <see cref="FargoErrorType"/>, adds the error type. The instance and trace id are added for every
    /// problem by <see cref="ProblemDetailsHostingExtensions.AddFargoProblemDetails"/>.
    /// </summary>
    public static ValueTask WriteAsync(
        IProblemDetailsService problemDetailsService,
        HttpContext httpContext,
        Exception exception,
        ProblemDetails problem,
        FargoErrorType? errorType = null)
    {
        httpContext.Response.StatusCode = problem.Status ?? StatusCodes.Status400BadRequest;

        if (errorType is not null)
        {
            problem.Extensions[ProblemDetailsExtensionNames.ErrorType] = errorType;
        }

        return problemDetailsService.WriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception,
        });
    }
}
