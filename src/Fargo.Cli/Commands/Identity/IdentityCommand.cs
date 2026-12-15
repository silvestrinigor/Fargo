using Fargo.Client;
using Fargo.Client.Authentication;
using System.CommandLine;

namespace Fargo.Cli.Commands.Identity;

public sealed class IdentityCommand : Command
{
    public IdentityCommand(FargoApiClient client, ITokenStore tokenStore)
        : base("identity", "Authenticate with the Fargo server (login, logout, change password, who am I).")
    {
        Add(new LoginCommand(client, tokenStore));

        Add(new LogoutCommand(client, tokenStore));

        Add(new ChangePasswordCommand(client));

        Add(new MeCommand(client));
    }
}
