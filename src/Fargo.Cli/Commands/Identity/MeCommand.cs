using Fargo.Cli.Output;
using Fargo.Client;
using System.CommandLine;

namespace Fargo.Cli.Commands.Identity;

public sealed class MeCommand : Command
{
    public MeCommand(FargoApiClient client)
        : base("me", """
            Show who you are signed in as.

            Needs no permission: a user can always read their own identity.

            Examples:
              fargo identity me
            """)
    {
        SetAction(async (parseResult, cancellationToken) =>
        {
            var me = await client.V1.Identity.Me.GetAsync(cancellationToken: cancellationToken);

            if (me is null)
            {
                Console.Error.WriteLine("The signed-in user was not found.");
                return 1;
            }

            new DetailWriter()
                .Title("Current user")
                .Field("GUID", me.Guid)
                .Field("Username", me.Nameid)
                .Field("First name", me.FirstName?.ToString())
                .Field("Last name", me.LastName?.ToString())
                .Field("Description", me.Description)
                .Field("Admin", me.IsAdmin)
                .Field("Password change required at", me.PasswordChangeRequiredAt?.ToString("u"))
                .Write();

            return 0;
        });
    }
}
