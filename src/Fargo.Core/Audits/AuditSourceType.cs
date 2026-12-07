namespace Fargo.Core.Audits;

/// <remarks>
/// Stored in the database and in the <c>audit_source_types</c> reference table, so the values are append-only.
/// </remarks>
public enum AuditSourceType
{
    /// <summary>
    /// An HTTP request to the API.
    /// </summary>
    Http = 1,

    /// <summary>
    /// A message from an external integration, such as the inbox.
    /// </summary>
    Integration = 2,

    /// <summary>
    /// An internal background operation.
    /// </summary>
    System = 3,
}
