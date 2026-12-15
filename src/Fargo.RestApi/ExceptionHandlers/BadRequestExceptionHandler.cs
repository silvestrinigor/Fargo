using System.Text.Json;
using Fargo.Core.Common;
using Fargo.RestApi.Hosting;
using Fargo.RestApi.JsonConverters;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Fargo.RestApi.ExceptionHandlers;

/// <summary>
/// A request the API could not read. When a value in the body was rejected, the response names its field: the code
/// and parameters in <c>errorDetails</c>, and the English message in <c>errors</c>.
/// </summary>
public sealed class BadRequestExceptionHandler(
    IProblemDetailsService problemDetailsService)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is not BadHttpRequestException badRequest)
        {
            return false;
        }

        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "Invalid request",
            Detail = badRequest.InnerException?.Message ?? badRequest.Message,
        };

        var code = FargoErrorCodes.RequestInvalid;
        IReadOnlyDictionary<string, object?>? parameters = null;

        if (FindValueError(badRequest) is { } value)
        {
            var field = FieldOf(value.Path);

            code = value.Code;
            parameters = ParametersOf(value);
            problem.Detail = value.Message;

            if (field is not null)
            {
                problem.Extensions[ProblemDetailsExtensionNames.ErrorDetails] = new[]
                {
                    new ErrorDetail(field, value.Code, parameters)
                };

                problem.Extensions["errors"] = new Dictionary<string, string[]> { [field] = [value.Message] };
            }
        }

        await ProblemDetailsWriter.WriteAsync(
            problemDetailsService, httpContext, exception, problem, code: code, parameters: parameters);

        return true;
    }

    /// <summary>
    /// The values a rejected value reports with its code, read from the properties of its exception.
    /// </summary>
    internal static Dictionary<string, object?> ParametersOf(FargoValueJsonException exception) => exception switch
    {
        ValueOfTypeJsonException ex => new() { ["type"] = ex.TypeName },
        MeasureInvalidJsonException ex => new() { ["type"] = ex.TypeName, ["units"] = ex.Units },
        MeasureUnitInvalidJsonException ex => new() { ["type"] = ex.TypeName, ["unit"] = ex.Unit, ["units"] = ex.Units },
        _ => [],
    };

    private static FargoValueJsonException? FindValueError(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is FargoValueJsonException value)
            {
                return value;
            }
        }

        return null;
    }

    // "$.dimension.lengthX" is "dimension.lengthX"; the root itself names no field.
    private static string? FieldOf(string? path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return null;
        }

        var field = path.StartsWith("$.", StringComparison.Ordinal) ? path[2..] : path.TrimStart('$');

        return field.Length == 0 ? null : field;
    }

    private sealed record ErrorDetail(string Field, string Code, IReadOnlyDictionary<string, object?> Parameters);
}