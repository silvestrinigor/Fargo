using Fargo.Client.Models;
using Fargo.Web.Common;
using Fargo.Web.Resources;
using Fargo.Web.Users;
using System.ComponentModel.DataAnnotations;

namespace Fargo.Web.ServiceAccounts;

public sealed record ServiceAccountListItem(Guid Guid, string ClientId, string? Description, bool IsActive);

public sealed record ServiceAccountDetails(Guid Guid, string ClientId, string? Description, bool IsActive, ActorAccessModel Access);

/// <summary>
/// The client id and secret of a service account, returned once when it is created or its secret is rotated.
/// </summary>
/// <remarks>
/// The secret is shown once and never stored by the web app; drop the instance as soon as it has been shown.
/// </remarks>
public sealed record ServiceAccountCredentials(Guid Guid, string ClientId, string ClientSecret);

/// <summary>
/// The topics of the service account details and of its edit form.
/// </summary>
public static class ServiceAccountTabs
{
    public const string General = "general";

    public const string Permissions = "permissions";

    public const string Partitions = "partitions";

    public const string History = "history";
}

/// <summary>
/// The editable parts of a service account. Each topic goes to its own endpoint. The client id cannot change.
/// </summary>
public sealed class ServiceAccountEditModel
{
    [StringLength(500, ErrorMessageResourceType = typeof(ValidationText), ErrorMessageResourceName = nameof(ValidationText.DescriptionTooLong))]
    public string? Description { get; set; }

    public ActorAccessModel Access { get; init; } = new();

    public static ServiceAccountEditModel From(ServiceAccountDetails account) => new()
    {
        Description = account.Description,
        Access = account.Access.Copy()
    };

    public ServiceAccountEditModel Copy() => new() { Description = Description, Access = Access.Copy() };
}

/// <summary>
/// The request of one service account topic. Only one is set: a save covers the open topic.
/// </summary>
public sealed record ServiceAccountChanges(
    ServiceAccountUpdateDto? Fields = null,
    PermissionsChangeDto? Permissions = null,
    PartitionsChangeDto? Partitions = null)
{
    public bool HasChanges => Fields is not null || Permissions is not null || Partitions is not null;
}

public static class ServiceAccountChangesBuilder
{
    public static ServiceAccountChanges Build(ServiceAccountEditModel original, ServiceAccountEditModel edited, string topic) => topic switch
    {
        ServiceAccountTabs.General => new ServiceAccountChanges(Fields: Fields(original, edited)),
        ServiceAccountTabs.Permissions => new ServiceAccountChanges(Permissions: ActorAccessChanges.Permissions(original.Access, edited.Access)),
        ServiceAccountTabs.Partitions => new ServiceAccountChanges(Partitions: ActorAccessChanges.Partitions(original.Access, edited.Access)),
        _ => new ServiceAccountChanges()
    };

    // An emptied description is sent as empty text, which clears it.
    private static ServiceAccountUpdateDto? Fields(ServiceAccountEditModel original, ServiceAccountEditModel edited)
    {
        var before = Blank(original.Description);
        var after = Blank(edited.Description);

        return string.Equals(before, after, StringComparison.Ordinal) ? null : new ServiceAccountUpdateDto { Description = after ?? string.Empty };
    }

    private static string? Blank(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}

/// <summary>
/// What a new service account needs: a client id. The description and partitions are optional.
/// </summary>
public sealed class ServiceAccountCreateModel
{
    [Required(ErrorMessageResourceType = typeof(ValidationText), ErrorMessageResourceName = nameof(ValidationText.NameidRequired))]
    [RegularExpression(UserRules.NameidPattern, ErrorMessageResourceType = typeof(ValidationText), ErrorMessageResourceName = nameof(ValidationText.NameidFormat))]
    public string ClientId { get; set; } = string.Empty;

    [StringLength(500, ErrorMessageResourceType = typeof(ValidationText), ErrorMessageResourceName = nameof(ValidationText.DescriptionTooLong))]
    public string? Description { get; set; }

    public List<NamedReference> Partitions { get; init; } = [];

    public bool HasInput => !string.IsNullOrWhiteSpace(ClientId) || !string.IsNullOrWhiteSpace(Description) || Partitions.Count > 0;
}
