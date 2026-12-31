using Fargo.Web.Audit;

namespace Fargo.Web.Components.Audit;

/// <summary>The data shown in the audit details dialog: the audit row the list already resolved.</summary>
public sealed record AuditDetailsContent(AuditRow Row);
