using System.ComponentModel.DataAnnotations;

namespace Fargo.Maintenance.Options;

/// <summary>
/// How often audit log retention runs and how much it deletes per statement. How long audit logs are kept is the
/// <c>AuditLogRetention</c> setting, changed through the API; with no value nothing is deleted.
/// </summary>
public sealed class AuditLogRetentionOptions
{
    public const string SectionName = "Maintenance:AuditLogRetention";

    [Range(typeof(TimeSpan), "00:00:01", "1.00:00:00")]
    public TimeSpan Interval { get; set; } = TimeSpan.FromHours(1);

    /// <summary>
    /// Audit logs deleted per statement.
    /// </summary>
    [Range(1, 100_000)]
    public int BatchSize { get; set; } = 1000;
}
