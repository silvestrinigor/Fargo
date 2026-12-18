using Fargo.Client.Models;
using Fargo.Web.Common;
using Fargo.Web.Resources;
using System.ComponentModel.DataAnnotations;

namespace Fargo.Web.Users;

/// <summary>
/// The editable parts of a user, as the edit form binds them. Each topic (<see cref="UserTabs"/>) goes to its own
/// endpoint and permission.
/// </summary>
/// <remarks>
/// The limits match the API contract. The API cannot clear a first or last name once set, so the form refuses it.
/// </remarks>
public sealed class UserEditModel : IValidatableObject
{
    [Required(ErrorMessageResourceType = typeof(ValidationText), ErrorMessageResourceName = nameof(ValidationText.NameidRequired))]
    [RegularExpression(UserRules.NameidPattern, ErrorMessageResourceType = typeof(ValidationText), ErrorMessageResourceName = nameof(ValidationText.NameidFormat))]
    public string Nameid { get; set; } = string.Empty;

    [StringLength(50, ErrorMessageResourceType = typeof(ValidationText), ErrorMessageResourceName = nameof(ValidationText.FirstNameTooLong))]
    public string? FirstName { get; set; }

    [StringLength(100, ErrorMessageResourceType = typeof(ValidationText), ErrorMessageResourceName = nameof(ValidationText.LastNameTooLong))]
    public string? LastName { get; set; }

    [StringLength(500, ErrorMessageResourceType = typeof(ValidationText), ErrorMessageResourceName = nameof(ValidationText.DescriptionTooLong))]
    public string? Description { get; set; }

    public List<NamedReference> Groups { get; init; } = [];

    public ActorAccessModel Access { get; init; } = new();

    /// <summary>The names the user had when the edit started; a set name cannot be cleared.</summary>
    public string? OriginalFirstName { get; init; }

    public string? OriginalLastName { get; init; }

    public static UserEditModel From(UserDetails user) => new()
    {
        Nameid = user.Nameid,
        FirstName = user.FirstName,
        LastName = user.LastName,
        Description = user.Description,
        Groups = [.. user.Groups],
        Access = user.Access.Copy(),
        OriginalFirstName = user.FirstName,
        OriginalLastName = user.LastName
    };

    public UserEditModel Copy() => new()
    {
        Nameid = Nameid,
        FirstName = FirstName,
        LastName = LastName,
        Description = Description,
        Groups = [.. Groups],
        Access = Access.Copy(),
        OriginalFirstName = OriginalFirstName,
        OriginalLastName = OriginalLastName
    };

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!string.IsNullOrWhiteSpace(OriginalFirstName) && string.IsNullOrWhiteSpace(FirstName))
        {
            yield return new ValidationResult(ValidationText.NameCannotBeCleared, [nameof(FirstName)]);
        }

        if (!string.IsNullOrWhiteSpace(OriginalLastName) && string.IsNullOrWhiteSpace(LastName))
        {
            yield return new ValidationResult(ValidationText.NameCannotBeCleared, [nameof(LastName)]);
        }
    }
}

/// <summary>
/// The request of one user topic. Only one is set: a save covers the open topic.
/// </summary>
public sealed record UserChanges(
    UserUpdateDto? Fields = null,
    UserGroupsChangeDto? Groups = null,
    PermissionsChangeDto? Permissions = null,
    PartitionsChangeDto? Partitions = null)
{
    public bool HasChanges => Fields is not null || Groups is not null || Permissions is not null || Partitions is not null;
}

/// <summary>
/// Compares an edited user with the values it started from and builds the request for the open topic.
/// </summary>
/// <remarks>
/// Text is compared trimmed. An emptied description is sent as empty text, which clears it.
/// </remarks>
public static class UserChangesBuilder
{
    public static UserChanges Build(UserEditModel original, UserEditModel edited, string topic) => topic switch
    {
        UserTabs.General => new UserChanges(Fields: Fields(original, edited)),
        UserTabs.Groups => new UserChanges(Groups: Groups(original, edited)),
        UserTabs.Permissions => new UserChanges(Permissions: ActorAccessChanges.Permissions(original.Access, edited.Access)),
        UserTabs.Partitions => new UserChanges(Partitions: ActorAccessChanges.Partitions(original.Access, edited.Access)),
        _ => new UserChanges()
    };

    private static UserUpdateDto? Fields(UserEditModel original, UserEditModel edited)
    {
        var fields = new UserUpdateDto();
        var any = false;

        if (Text.Changed(original.Nameid, edited.Nameid, out var nameid) && nameid is not null)
        {
            fields.Nameid = nameid;
            any = true;
        }

        if (Text.Changed(original.FirstName, edited.FirstName, out var first) && first is not null)
        {
            fields.FirstName = first;
            any = true;
        }

        if (Text.Changed(original.LastName, edited.LastName, out var last) && last is not null)
        {
            fields.LastName = last;
            any = true;
        }

        if (Text.Changed(original.Description, edited.Description, out var description))
        {
            fields.Description = description ?? string.Empty;
            any = true;
        }

        return any ? fields : null;
    }

    private static UserGroupsChangeDto? Groups(UserEditModel original, UserEditModel edited)
    {
        var before = original.Groups.Select(g => g.Guid).ToHashSet();
        var after = edited.Groups.Select(g => g.Guid).ToHashSet();

        var add = after.Except(before).Select(g => (Guid?)g).ToList();
        var remove = before.Except(after).Select(g => (Guid?)g).ToList();

        return add.Count + remove.Count == 0
            ? null
            : new UserGroupsChangeDto { UserGroupsToAdd = add, UserGroupsToRemove = remove };
    }
}

/// <summary>
/// The editable parts of a user group. Each topic (<see cref="UserGroupTabs"/>) goes to its own endpoint.
/// </summary>
public sealed class UserGroupEditModel
{
    [Required(ErrorMessageResourceType = typeof(ValidationText), ErrorMessageResourceName = nameof(ValidationText.NameidRequired))]
    [RegularExpression(UserRules.NameidPattern, ErrorMessageResourceType = typeof(ValidationText), ErrorMessageResourceName = nameof(ValidationText.NameidFormat))]
    public string Nameid { get; set; } = string.Empty;

    [StringLength(500, ErrorMessageResourceType = typeof(ValidationText), ErrorMessageResourceName = nameof(ValidationText.DescriptionTooLong))]
    public string? Description { get; set; }

    /// <summary><see langword="null"/> for a group at the top of the hierarchy.</summary>
    public Guid? ParentGuid { get; set; }

    public ActorAccessModel Access { get; init; } = new();

    public static UserGroupEditModel From(UserGroupDetails group) => new()
    {
        Nameid = group.Nameid,
        Description = group.Description,
        ParentGuid = group.ParentGuid,
        Access = group.Access.Copy()
    };

    public UserGroupEditModel Copy() => new()
    {
        Nameid = Nameid,
        Description = Description,
        ParentGuid = ParentGuid,
        Access = Access.Copy()
    };
}

/// <summary>
/// The request of one user group topic. For the hierarchy, <paramref name="NewParentGuid"/> sets a parent and
/// <paramref name="RemoveParent"/> takes the group to the top.
/// </summary>
public sealed record UserGroupChanges(
    UserGroupUpdateDto? Fields = null,
    Guid? NewParentGuid = null,
    bool RemoveParent = false,
    PermissionsChangeDto? Permissions = null,
    PartitionsChangeDto? Partitions = null)
{
    public bool HasChanges
        => Fields is not null || NewParentGuid is not null || RemoveParent || Permissions is not null || Partitions is not null;
}

public static class UserGroupChangesBuilder
{
    public static UserGroupChanges Build(UserGroupEditModel original, UserGroupEditModel edited, string topic) => topic switch
    {
        UserGroupTabs.General => new UserGroupChanges(Fields: Fields(original, edited)),
        UserGroupTabs.Hierarchy when edited.ParentGuid != original.ParentGuid => edited.ParentGuid is { } parent
            ? new UserGroupChanges(NewParentGuid: parent)
            : new UserGroupChanges(RemoveParent: true),
        UserGroupTabs.Permissions => new UserGroupChanges(Permissions: ActorAccessChanges.Permissions(original.Access, edited.Access)),
        UserGroupTabs.Partitions => new UserGroupChanges(Partitions: ActorAccessChanges.Partitions(original.Access, edited.Access)),
        _ => new UserGroupChanges()
    };

    private static UserGroupUpdateDto? Fields(UserGroupEditModel original, UserGroupEditModel edited)
    {
        var fields = new UserGroupUpdateDto();
        var any = false;

        if (Text.Changed(original.Nameid, edited.Nameid, out var nameid) && nameid is not null)
        {
            fields.Nameid = nameid;
            any = true;
        }

        if (Text.Changed(original.Description, edited.Description, out var description))
        {
            fields.Description = description ?? string.Empty;
            any = true;
        }

        return any ? fields : null;
    }
}

/// <summary>
/// What a new user needs: a nameid and an initial password. The rest is optional.
/// </summary>
public sealed class UserCreateModel
{
    [Required(ErrorMessageResourceType = typeof(ValidationText), ErrorMessageResourceName = nameof(ValidationText.NameidRequired))]
    [RegularExpression(UserRules.NameidPattern, ErrorMessageResourceType = typeof(ValidationText), ErrorMessageResourceName = nameof(ValidationText.NameidFormat))]
    public string Nameid { get; set; } = string.Empty;

    [StringLength(50, ErrorMessageResourceType = typeof(ValidationText), ErrorMessageResourceName = nameof(ValidationText.FirstNameTooLong))]
    public string? FirstName { get; set; }

    [StringLength(100, ErrorMessageResourceType = typeof(ValidationText), ErrorMessageResourceName = nameof(ValidationText.LastNameTooLong))]
    public string? LastName { get; set; }

    [StringLength(500, ErrorMessageResourceType = typeof(ValidationText), ErrorMessageResourceName = nameof(ValidationText.DescriptionTooLong))]
    public string? Description { get; set; }

    [Required(ErrorMessageResourceType = typeof(ValidationText), ErrorMessageResourceName = nameof(ValidationText.PasswordRequired))]
    [StringLength(512, MinimumLength = 9, ErrorMessageResourceType = typeof(ValidationText), ErrorMessageResourceName = nameof(ValidationText.UserPasswordLength))]
    public string Password { get; set; } = string.Empty;

    /// <summary>How many days a password lasts before it must be changed; none when empty.</summary>
    [Range(1, 3650, ErrorMessageResourceType = typeof(ValidationText), ErrorMessageResourceName = nameof(ValidationText.PasswordExpirationRange))]
    public int? PasswordExpirationDays { get; set; }

    public List<NamedReference> Groups { get; init; } = [];

    public List<NamedReference> Partitions { get; init; } = [];

    public bool HasInput
        => !string.IsNullOrWhiteSpace(Nameid) || !string.IsNullOrWhiteSpace(FirstName) || !string.IsNullOrWhiteSpace(LastName)
            || !string.IsNullOrWhiteSpace(Description) || !string.IsNullOrEmpty(Password) || Groups.Count > 0 || Partitions.Count > 0;
}

/// <summary>
/// What a new user group needs: a nameid. The parent, description and partitions are optional.
/// </summary>
public sealed class UserGroupCreateModel
{
    [Required(ErrorMessageResourceType = typeof(ValidationText), ErrorMessageResourceName = nameof(ValidationText.NameidRequired))]
    [RegularExpression(UserRules.NameidPattern, ErrorMessageResourceType = typeof(ValidationText), ErrorMessageResourceName = nameof(ValidationText.NameidFormat))]
    public string Nameid { get; set; } = string.Empty;

    [StringLength(500, ErrorMessageResourceType = typeof(ValidationText), ErrorMessageResourceName = nameof(ValidationText.DescriptionTooLong))]
    public string? Description { get; set; }

    public Guid? ParentGuid { get; set; }

    public List<NamedReference> Partitions { get; init; } = [];

    public bool HasInput
        => !string.IsNullOrWhiteSpace(Nameid) || !string.IsNullOrWhiteSpace(Description) || Partitions.Count > 0;
}

/// <summary>
/// The rules the API applies to nameids, mirrored so the form says what is wrong before sending.
/// </summary>
public static class UserRules
{
    /// <summary>
    /// 3 to 100 characters: letters, digits, '.', '_' and '-', starting and ending with a letter or digit, with no two
    /// special characters in a row.
    /// </summary>
    public const string NameidPattern = @"^(?=.{3,100}$)[\p{L}\p{Nd}](?:[\p{L}\p{Nd}]|[._-](?=[\p{L}\p{Nd}]))*$";
}

internal static class Text
{
    public static bool Changed(string? original, string? edited, out string? value)
    {
        value = Normalize(edited);

        return !string.Equals(Normalize(original), value, StringComparison.Ordinal);
    }

    public static string? Normalize(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
