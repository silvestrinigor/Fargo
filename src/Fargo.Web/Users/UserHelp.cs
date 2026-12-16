using Fargo.Web.Common;
using Fargo.Web.Resources;

namespace Fargo.Web.Users;

/// <summary>
/// The explanations behind the information buttons of the Users page and its forms.
/// </summary>
/// <remarks>
/// The texts are the <c>Help_{Key}_*</c> entries of <c>Resources/UserText.resx</c>, kept in line with
/// <c>docs/concepts/users-and-groups.md</c>.
/// </remarks>
public static class UserHelp
{
    public static readonly HelpTopic Tree = HelpTopic.Localized<UserText>("Tree", 3);

    public static readonly HelpTopic General = HelpTopic.Localized<UserText>("General", 2);

    public static readonly HelpTopic Groups = HelpTopic.Localized<UserText>("Groups", 2);

    public static readonly HelpTopic Permissions = HelpTopic.Localized<UserText>("Permissions", 2);

    public static readonly HelpTopic Partitions = HelpTopic.Localized<UserText>("Partitions", 3);

    public static readonly HelpTopic Password = HelpTopic.Localized<UserText>("Password", 2);

    public static readonly HelpTopic PasswordReset = HelpTopic.Localized<UserText>("PasswordReset", 2);

    public static readonly HelpTopic GroupGeneral = HelpTopic.Localized<UserText>("GroupGeneral", 2);

    public static readonly HelpTopic Hierarchy = HelpTopic.Localized<UserText>("Hierarchy", 2);

    public static readonly HelpTopic Members = HelpTopic.Localized<UserText>("Members", 2);

    public static readonly HelpTopic GroupPermissions = HelpTopic.Localized<UserText>("GroupPermissions", 2);

    public static readonly HelpTopic GroupPartitions = HelpTopic.Localized<UserText>("GroupPartitions", 2);

    public static readonly HelpTopic CreateUser = HelpTopic.Localized<UserText>("CreateUser", 2);

    public static readonly HelpTopic CreateGroup = HelpTopic.Localized<UserText>("CreateGroup", 2);

    /// <summary>Why users appear under a "Group you cannot see" placeholder. Shared with the reference texts.</summary>
    public static readonly HelpTopic RestrictedGroup = HelpTopic.Localized<ReferenceText>("RestrictedGroupNode", 2);
}
