using System.CommandLine;

namespace Fargo.Cli.Commands.Items;

internal static class EnforceMaxMassOption
{
    public static Option<bool> Create()
        => new("--enforce-max-mass")
        {
            Description = "Reject the request when the destination container would exceed its maximum mass. Off by default: without it the container can end up over its maximum."
        };
}
