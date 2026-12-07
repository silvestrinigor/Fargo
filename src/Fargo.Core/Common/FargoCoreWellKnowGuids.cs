namespace Fargo.Core.Common;

public static class FargoCoreWellKnowGuids
{
    private const string globalPartitionGuidString = "00000000-0000-0000-0000-000000000002";

    private const string administratorsUserGroupGuidString = "00000000-0000-0000-0000-000000000003";

    private const string adminUserGuidString = "00000000-0000-0000-0000-000000000004";

    private const string systemActorGuidString = "00000000-0000-0000-0000-000000000005";

    public static Guid GlobalPartitionGuid => new(globalPartitionGuidString);

    public static Guid AdministratorsUserGroupGuid => new(administratorsUserGroupGuidString);

    public static Guid AdminUserGuid => new(adminUserGuidString);

    /// <summary>
    /// Stands for the application itself as the actor of a record that no authenticated actor caused, such as an
    /// event written by a background service or one that predates actor tracking. It is not an actor row.
    /// </summary>
    public static Guid SystemActorGuid => new(systemActorGuidString);
}
