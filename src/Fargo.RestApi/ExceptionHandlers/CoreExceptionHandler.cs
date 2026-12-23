using Fargo.Core.Common;
using Fargo.Core.Exceptions.Actors;
using Fargo.Core.Exceptions.Articles;
using Fargo.Core.Exceptions.Entities;
using Fargo.Core.Exceptions.Items;
using Fargo.Core.Exceptions.Settings;
using Fargo.Core.Exceptions.SupplyOrders;
using Fargo.Core.Exceptions.Units;
using Fargo.Core.Exceptions.UserGroups;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Fargo.RestApi.ExceptionHandlers;

public sealed class CoreExceptionHandler(
    IProblemDetailsService problemDetailsService)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is not FargoCoreException coreException)
        {
            return false;
        }

        var problem = new ProblemDetails
        {
            Status = coreException.ErrorType == FargoErrorType.Conflict
                ? StatusCodes.Status409Conflict
                : StatusCodes.Status400BadRequest,
            Title = coreException.ErrorType switch
            {
                FargoErrorType.Conflict => "Conflict.",
                FargoErrorType.InvalidOperation => "Core invalid operation.",
                _ => "Core error.",
            },
            Detail = coreException.Message,
        };

        await ProblemDetailsWriter.WriteAsync(
            problemDetailsService, httpContext, exception, problem, coreException.ErrorType,
            coreException.Code, ParametersOf(coreException));

        return true;
    }

    /// <summary>
    /// The values an error reports with its code, read from the properties of its exception. Never values of
    /// entities the caller may not see.
    /// </summary>
    internal static Dictionary<string, object?> ParametersOf(FargoCoreException exception) => exception switch
    {
        UserAdminPermissionCannotBeRevokedFargoCoreException ex => new() { ["actionType"] = ex.ActionType.ToString() },
        UserGroupAdministratorsPermissionCannotBeRevokedFargoCoreException ex => new() { ["actionType"] = ex.ActionType.ToString() },
        UserNameidInUseFargoCoreException ex => new() { ["nameid"] = ex.Nameid.Value },
        UserGroupNameidInUseFargoCoreException ex => new() { ["nameid"] = ex.Nameid.Value },
        ArticleTrackingModeInvalidFargoCoreException ex => new() { ["trackingMode"] = (int)ex.TrackingMode },
        ArticleExternalIdInUseFargoCoreException ex => new() { ["externalId"] = ex.ExternalId.Value },
        ItemNotActiveFargoCoreException ex => new() { ["status"] = ex.Status.ToString() },
        ItemNotConsumedFargoCoreException ex => new() { ["status"] = ex.Status.ToString() },
        ItemContainerMaxQuantityExceededFargoCoreException ex => new() { ["maxQuantity"] = ex.MaxQuantity },
        EntityPartitionLimitExceededFargoCoreException ex => new() { ["max"] = ex.Max },
        ItemContainerMaxMassExceededFargoCoreException ex => new()
        {
            ["maxMass"] = (double)ex.MaxMass.Value,
            ["unit"] = ex.MaxMass.Unit.ToString(),
            ["unknownCount"] = ex.UnknownCount,
        },
        ItemContainerMaxVolumeExceededFargoCoreException ex => new()
        {
            ["maxVolume"] = (double)ex.MaxVolume.Value,
            ["unit"] = ex.MaxVolume.Unit.ToString(),
            ["unknownCount"] = ex.UnknownCount,
        },
        SupplyOrderStatusFargoCoreException ex => new() { ["status"] = ex.Status.ToString() },
        SettingRetentionOutOfRangeFargoCoreException ex => new()
        {
            ["key"] = ex.Key.ToString(),
            ["minDays"] = (int)ex.Minimum.TotalDays,
            ["maxDays"] = (int)ex.Maximum.TotalDays,
        },
        SettingKeyUnknownFargoCoreException ex => new() { ["key"] = ex.Key.ToString() },
        SettingScopeUnknownFargoCoreException ex => new() { ["scope"] = ex.Scope.ToString() },
        SettingScopeNotAllowedFargoCoreException ex => new() { ["key"] = ex.Key.ToString() },
        MeasureUnitNotSupportedFargoCoreException ex => new() { ["unit"] = ex.Unit, ["units"] = ex.Units },
        _ => [],
    };
}
