using Fargo.Application.Common.Requests;
using Fargo.Core.Audits;
using Microsoft.AspNetCore.Http;
using System.Net;

namespace Fargo.Infrastructure.Security;

/// <summary>
/// Describes the HTTP request being handled. Outside a request (a worker) it reports a system source.
/// </summary>
/// <remarks>
/// The address is the connection's remote address. Behind a reverse proxy it is the client's address only when
/// the API's forwarded-headers handling is enabled with the proxy listed as trusted; the raw
/// <c>X-Forwarded-For</c> header is never read here because any client can set it.
/// </remarks>
public sealed class HttpRequestContext(IHttpContextAccessor httpContextAccessor) : IRequestContext
{
    private HttpContext? HttpContext => httpContextAccessor.HttpContext;

    public AuditSourceType SourceType => HttpContext is null ? AuditSourceType.System : AuditSourceType.Http;

    public IPAddress? IpAddress
    {
        get
        {
            var address = HttpContext?.Connection.RemoteIpAddress;

            return address is { IsIPv4MappedToIPv6: true } ? address.MapToIPv4() : address;
        }
    }

    public bool IsLlmRequest
        => HttpContext?.Request.Headers[RequestHeaders.ClientKind]
            .Any(value => string.Equals(value?.Trim(), RequestHeaders.LlmClientKind, StringComparison.OrdinalIgnoreCase))
            == true;
}
