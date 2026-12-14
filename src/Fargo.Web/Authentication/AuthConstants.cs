namespace Fargo.Web.Authentication;

/// <summary>
/// Shared names for the cookie claim that carries the server-side session id and
/// the distributed-cache key prefixes that store the Fargo tokens.
/// </summary>
public static class AuthConstants
{
    /// <summary>
    /// Claim on the authenticated principal that links the browser's auth cookie
    /// to the server-side token entry in the distributed cache. The cookie never
    /// carries the Fargo tokens themselves.
    /// </summary>
    public const string SessionIdClaim = "fargo:sid";

    /// <summary>
    /// Cache key prefix for a one-time sign-in ticket. The login page validates
    /// credentials in the circuit, parks the tokens under a ticket, then
    /// redirects to the sign-in endpoint, which runs in an HTTP request and can
    /// write the auth cookie.
    /// </summary>
    public const string TicketKeyPrefix = "fargo:signin-ticket:";

    /// <summary>
    /// Cache key prefix for an established session's tokens.
    /// </summary>
    public const string SessionKeyPrefix = "fargo:session:";

    /// <summary>
    /// How long a one-time sign-in ticket is valid before the user must sign in again.
    /// </summary>
    public static readonly TimeSpan TicketLifetime = TimeSpan.FromMinutes(2);

    /// <summary>
    /// Maximum lifetime of a signed-in session. Access tokens are refreshed
    /// within this window; once it passes the user signs in again.
    /// </summary>
    public static readonly TimeSpan SessionLifetime = TimeSpan.FromHours(8);
}
