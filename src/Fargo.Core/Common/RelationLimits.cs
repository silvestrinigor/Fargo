namespace Fargo.Core.Common;

/// <summary>
/// Fixed ceilings on how many relations of one kind an entity may hold. They are performance guardrails baked into
/// the code, not business rules or per-deployment settings; raising one is a deliberate change here.
/// </summary>
public static class RelationLimits
{
    /// <summary>
    /// The most partitions one entity may be a direct member of, counting the global partition. Keeps an entity from
    /// spreading across so many partitions that membership queries and the UI degrade.
    /// </summary>
    public const int MaxPartitionMemberships = 100;
}
