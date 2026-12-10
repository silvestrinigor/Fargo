using System.CommandLine;

namespace Fargo.Cli.Commands;

/// <summary>
/// Resolves <c>--api-server</c> ahead of the main command tree so the override can be applied before the HTTP
/// client is built. Unlike the credential options, it is never declared by a subcommand, so a lightweight probe
/// parse is unambiguous.
/// </summary>
public sealed class GlobalServerValue
{
    private GlobalServerValue()
    {
    }

    public Uri? ApiServer { get; private init; }

    public string? Error { get; private init; }

    public static GlobalServerValue Parse(string[] args, GlobalOptions globalOptions)
    {
        // A dedicated option instance is used so the shared one can still be attached to the real
        // command tree without having two parents. Unmatched tokens are ignored.
        var apiServerOption = new Option<string?>(globalOptions.ApiServer.Name);

        var probe = new RootCommand
        {
            TreatUnmatchedTokensAsErrors = false
        };

        probe.Options.Add(apiServerOption);

        var result = probe.Parse(args);

        var apiServer = result.GetValue(apiServerOption);

        if (string.IsNullOrWhiteSpace(apiServer))
        {
            return new GlobalServerValue();
        }

        if (!Uri.TryCreate(apiServer, UriKind.Absolute, out var apiServerUri)
            || (apiServerUri.Scheme != Uri.UriSchemeHttp
                && apiServerUri.Scheme != Uri.UriSchemeHttps))
        {
            return new GlobalServerValue
            {
                Error = $"Invalid {apiServerOption.Name} value: '{apiServer}'. Provide an absolute http or https URL."
            };
        }

        return new GlobalServerValue { ApiServer = apiServerUri };
    }
}
