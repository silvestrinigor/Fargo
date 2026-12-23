namespace Fargo.Core.Common;

/// <summary>
/// Fixed ceilings on the size of the whole system. They are performance and safety guardrails baked into the code,
/// not business rules or per-deployment settings; raising one is a deliberate change here.
/// </summary>
public static class SystemLimits
{
    /// <summary>
    /// The most partitions that may exist at once, counting the global partition. Keeps the partition tree from
    /// growing so large that tree, access and membership queries degrade.
    /// </summary>
    public const int MaxPartitions = 1000;
}
