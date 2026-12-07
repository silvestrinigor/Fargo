using System.CommandLine;

namespace Fargo.Cli.Commands.Items;

internal static class EnforceMaxVolumeOption
{
    public static Option<bool> Create()
        => new("--enforce-max-volume")
        {
            Description = "Reject the request when the destination container would exceed its maximum volume, the volumes of what is directly inside it. Off by default: without it the container can end up over its maximum."
        };
}
