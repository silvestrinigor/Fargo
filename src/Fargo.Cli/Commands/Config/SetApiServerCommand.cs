using Fargo.Cli.Configurations;
using Fargo.Cli.Output;
using System.CommandLine;

namespace Fargo.Cli.Commands.Config;

public sealed class SetApiServerCommand : Command
{
    public SetApiServerCommand(IFargoCliConfigurationStore configurationStore)
        : base("set-api-server", """
            Set and persist the URL of the Fargo API the CLI connects to by default.

            This is used when a command does not pass --api-server explicitly.

            Examples:
              fargo config set-api-server --url https://localhost:7563
            """)
    {
        var urlOption = new Option<string>("--url")
        {
            Description = "The Fargo API URL (e.g. https://localhost:7563).",
            Required = true
        };

        Add(urlOption);

        SetAction(parseResult =>
        {
            var url = parseResult.GetValue(urlOption)!;

            if (!Uri.TryCreate(url, UriKind.Absolute, out var server)
                || (server.Scheme != Uri.UriSchemeHttp
                    && server.Scheme != Uri.UriSchemeHttps))
            {
                Console.Error.WriteLine(
                    $"Invalid API URL: '{url}'. Provide an absolute http or https URL.");
                return 1;
            }

            var configuration = configurationStore.Load();

            configuration.ApiServer = server;

            configurationStore.Save(configuration);

            StatusWriter.Success("API URL updated.", ("API", server.ToString()));

            return 0;
        });
    }
}
