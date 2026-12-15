using Fargo.Client;
using Fargo.Mcp.Authentication;
using ModelContextProtocol.Server;
using System.ComponentModel;

namespace Fargo.Mcp.Tools;

[McpServerToolType]
public static class IdentityTools
{
    [McpServerTool(Name = "fargo_identity_me")]
    [Description("Get the user the MCP server is signed in as: guid, username, names, description, whether it is the administrator, and when the password must change. Needs no permission.")]
    public static async Task<IdentityMeSummary?> GetMeAsync(
        FargoApiClient client,
        FargoAuthenticator authenticator,
        CancellationToken cancellationToken = default)
    {
        await authenticator.EnsureAuthenticatedAsync(cancellationToken);

        var me = await client.V1.Identity.Me.GetAsync(cancellationToken: cancellationToken);

        return me?.ToSummary();
    }
}
