using Fargo.Core.Entities.Actors.ServiceAccounts;
using System.Linq.Expressions;

namespace Fargo.Application.Dtos.ServiceAccounts;

/// <summary>
/// What a service account list returns: the account's own columns, without the permissions, partitions and partition
/// accesses. <see cref="ServiceAccountDto"/>, from the get-by-guid query, has the rest. Never exposes the secret.
/// </summary>
public sealed record ServiceAccountSummaryDto(
    Guid Guid,
    string ClientId,
    string Description,
    bool IsActive
);

public static class ServiceAccountSummaryDtoMappings
{
    /// <summary>
    /// Translated to SQL by EF Core. It reads only the account and its actor row, not the collections. The value
    /// objects are cast to string through their registered value converters.
    /// </summary>
    public static readonly Expression<Func<ServiceAccount, ServiceAccountSummaryDto>> Projection = account => new ServiceAccountSummaryDto(
        account.ActorGuid,
        (string)account.Actor.Nameid,
        (string)account.Actor.Description,
        account.Actor.IsActive);
}
