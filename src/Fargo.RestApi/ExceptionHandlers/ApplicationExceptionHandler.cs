using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Exceptions;
using Fargo.Application.Exceptions.Actors;
using Fargo.Application.Exceptions.Identity;
using Fargo.Application.Exceptions.Items;
using Fargo.Application.Exceptions.Partitions;
using Fargo.Application.Exceptions.ServiceAccounts;
using Fargo.Application.Exceptions.Settings;
using Fargo.Application.Exceptions.Stock;
using Fargo.Core.Common;
using Fargo.RestApi.Hosting;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Fargo.RestApi.ExceptionHandlers;

public sealed class ApplicationExceptionHandler(IProblemDetailsService problemDetailsService) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is not FargoApplicationException appException)
        {
            return false;
        }

        ProblemDetails problem;

        // The specific code of a known exception; any other one reports its own code or the generic one.
        var code = appException.Code;
        var parameters = ParametersOf(appException);

        switch (appException)
        {
            case ActorAccessDeniedFargoApplicationException ex:

                problem = new ProblemDetails
                {
                    Status = StatusCodes.Status403Forbidden,
                    Title = "Access denied.",
                    Detail = ex.Message,
                };

                problem.Extensions[ProblemDetailsExtensionNames.ActorGuid] = ex.ActorGuid;
                problem.Extensions[ProblemDetailsExtensionNames.ActorType] = ex.ActorType;
                problem.Extensions[ProblemDetailsExtensionNames.EntityGuid] = ex.EntityGuid;
                problem.Extensions[ProblemDetailsExtensionNames.EntityType] = ex.EntityType;
                code ??= FargoErrorCodes.ActorAccessDenied;
                parameters["entityType"] = ex.EntityType;

                break;

            case ActorPermissionDeniedFargoApplicationException ex:

                problem = new ProblemDetails
                {
                    Status = StatusCodes.Status403Forbidden,
                    Title = "Permission denied.",
                    Detail = ex.Message,
                };

                problem.Extensions[ProblemDetailsExtensionNames.ActorGuid] = ex.ActorGuid;
                problem.Extensions[ProblemDetailsExtensionNames.ActorType] = ex.ActorType;
                problem.Extensions[ProblemDetailsExtensionNames.ActionType] = ex.ActionType;
                code ??= FargoErrorCodes.ActorPermissionDenied;
                parameters["actionType"] = ex.ActionType;

                break;

            case EntityNotFoundFargoApplicationException ex:

                problem = new ProblemDetails
                {
                    Status = StatusCodes.Status404NotFound,
                    Title = "Entity not found.",
                    Detail = ex.Message,
                };

                problem.Extensions[ProblemDetailsExtensionNames.EntityGuid] = ex.EntityGuid;
                problem.Extensions[ProblemDetailsExtensionNames.EntityType] = ex.EntityType;
                code ??= FargoErrorCodes.EntityNotFound;
                parameters["entityType"] = ex.EntityType;

                break;

            case ActorWithoutPartitionAccessFargoApplicationException ex:

                problem = new ProblemDetails
                {
                    Status = StatusCodes.Status403Forbidden,
                    Title = "No partition access.",
                    Detail = ex.Message,
                };

                problem.Extensions[ProblemDetailsExtensionNames.ActorGuid] = ex.ActorGuid;
                problem.Extensions[ProblemDetailsExtensionNames.ActorType] = ex.ActorType;

                code ??= FargoErrorCodes.ActorNoPartitionAccess;

                break;

            case ActorNotFoundFargoApplicationException ex:

                problem = new ProblemDetails
                {
                    Status = StatusCodes.Status403Forbidden,
                    Title = "Actor not found.",
                    Detail = ex.Message,
                };

                problem.Extensions[ProblemDetailsExtensionNames.ActorGuid] = ex.ActorGuid;
                problem.Extensions[ProblemDetailsExtensionNames.ActorType] = ex.ActorType;

                code ??= FargoErrorCodes.ActorNotFound;
                parameters["actorType"] = ex.ActorType;

                break;

            case InvalidCredentialsFargoApplicationException ex:

                problem = new ProblemDetails
                {
                    Status = StatusCodes.Status401Unauthorized,
                    Title = "Invalid credentials.",
                    Detail = ex.Message,
                };

                code ??= FargoErrorCodes.IdentityInvalidCredentials;

                break;

            case UserPasswordChangeRequiredFargoApplicationException ex:

                problem = new ProblemDetails
                {
                    Status = StatusCodes.Status401Unauthorized,
                    Title = "Password change required.",
                    Detail = ex.Message,
                };

                problem.Extensions[ProblemDetailsExtensionNames.UserGuid] = ex.UserGuid;

                code ??= FargoErrorCodes.IdentityPasswordChangeRequired;

                break;

            case AuthenticationRateLimitFargoApplicationException ex:

                problem = new ProblemDetails
                {
                    Status = StatusCodes.Status429TooManyRequests,
                    Title = "Too many authentication attempts.",
                    Detail = ex.Message
                };

                problem.Extensions[ProblemDetailsExtensionNames.RetryAfter] = ex.RetryAfter;

                httpContext.Response.SetRetryAfter(ex.RetryAfter);

                code ??= FargoErrorCodes.IdentityTooManyAttempts;
                parameters["retryAfterSeconds"] = (int)Math.Ceiling(ex.RetryAfter.TotalSeconds);

                break;

            case IdempotencyKeyReusedFargoApplicationException ex:

                problem = new ProblemDetails
                {
                    Status = StatusCodes.Status422UnprocessableEntity,
                    Title = "Idempotency key reused.",
                    Detail = ex.Message,
                };

                code ??= FargoErrorCodes.IdempotencyKeyReused;

                break;

            default:

                problem = new ProblemDetails
                {
                    Status = appException.ErrorType == FargoErrorType.Conflict
                        ? StatusCodes.Status409Conflict
                        : StatusCodes.Status400BadRequest,
                    Title = appException.ErrorType == FargoErrorType.Conflict
                        ? "Conflict."
                        : "Application error.",
                    Detail = appException.Message,
                };

                break;
        }

        await ProblemDetailsWriter.WriteAsync(
            problemDetailsService, httpContext, exception, problem, appException.ErrorType, code, parameters);

        return true;
    }

    /// <summary>
    /// The values an error reports with its code, read from the properties of its exception. Never values of
    /// entities the caller may not see. The exceptions handled above add theirs in their own case.
    /// </summary>
    internal static Dictionary<string, object?> ParametersOf(FargoApplicationException exception) => exception switch
    {
        AssemblyNotKitOrPackFargoApplicationException ex => new() { ["articleType"] = ex.ArticleType.ToString() },
        ItemProducedAtInFutureFargoApplicationException ex => new() { ["producedAt"] = ex.ProducedAt },
        AssemblyComponentCountMismatchFargoApplicationException ex => new() { ["needed"] = ex.Needed, ["given"] = ex.Given },
        KitItemNotActiveFargoApplicationException ex => new() { ["status"] = ex.Status.ToString() },
        SettingDataLossNotAcknowledgedFargoApplicationException ex => new() { ["days"] = ex.Retention.TotalDays },
        StockInsufficientFargoApplicationException ex => new() { ["available"] = ex.Available, ["needed"] = ex.Needed },
        StockBeforeHorizonFargoApplicationException ex => new() { ["horizon"] = ex.Horizon },
        ActorPermissionChangeConflictingFargoApplicationException ex => new()
        {
            ["permissions"] = ex.Permissions.Select(p => p.ToString()).ToList(),
        },
        InvalidSortFieldFargoApplicationException ex => new() { ["field"] = ex.Field, ["allowedFields"] = ex.AllowedFields },
        ServiceAccountClientIdUnavailableFargoApplicationException ex => new() { ["clientId"] = ex.ClientId },
        PartitionLimitReachedFargoApplicationException ex => new() { ["max"] = ex.Max },
        _ => [],
    };
}
