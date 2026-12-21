using Fargo.Core.Audits;
using System.Net;

namespace Fargo.Application.Common.Requests;

/// <summary>
/// Where the command being handled came from. The audit log records it.
/// </summary>
/// <remarks>
/// Hosts that run commands without a request (workers) do not register one, and the audit decorator then records
/// <see cref="AuditSourceType.System"/>.
/// </remarks>
public interface IRequestContext
{
    AuditSourceType SourceType { get; }

    /// <summary>
    /// <see langword="null"/> when the origin is unknown or there is no network request.
    /// </summary>
    IPAddress? IpAddress { get; }
}
