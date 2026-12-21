#!/usr/bin/env bash

# Generates the CLI command reference for the docs site from the `fargo` CLI's
# own `--help` output, so the reference always matches the shipped commands.
#
# For each command group it writes docs/cli/reference/<group>.md containing the
# group's help and each subcommand's help, plus a reference/toc.yml.
#
# Run it before `docfx docs/docfx.json`. The docs CI workflow runs it automatically.

set -e

CLI_PROJECT="src/Fargo.Cli/Fargo.Cli.csproj"
BUILD_DIR="$(pwd)/artifacts/cli-docs"
CLI_DLL="$BUILD_DIR/fargo.dll"
REFERENCE_DIR="docs/cli/reference"

# Command groups and their subcommands. Keep in sync with CommandFactory.
# Format: "group|Title|sub1 sub2 ..."
CLI_GROUPS=(
    "config|Config|set-api-server get-api-server set-realtime-server get-realtime-server clear-realtime-server show"
    "identity|Identity|login logout change-password me"
    "article|Article|list tree get get-by-external-id inventory create update update-by-external-id set-active set-partitions events delete delete-by-external-id"
    "item|Item|list get create update assemble disassemble set-partitions move remove-from-container delete location moviments inventory usage item-events lost found"
    "stock|Stock|add remove move lost found assemble disassemble list"
    "partition|Partition|list tree get create update set-parent events delete"
    "user-group|User Group|list tree get create update set-active set-permissions set-partitions set-parent remove-parent events delete"
    "user|User|list get resolved-authorization create update set-active set-permissions set-groups set-partitions reset-password set-password-expiration remove-password-expiration events delete"
    "service-account|Service Account|list get create update set-active set-permissions set-partitions rotate-secret events delete"
    "audit|Audit|list get"
    "setting|Setting|list set list-event-publication set-event-publication"
    "metadata|Metadata|entity-types audit-log-types action-types actor-types article-types article-tracking-modes article-event-types supply-order-statuses audit-source-types user-event-types user-group-event-types service-account-event-types partition-event-types setting-keys event-types item-event-types stock-event-types capacity-bands error-types"
    "realtime|Realtime|watch"
)

echo "Building the Fargo CLI..."
dotnet build "$CLI_PROJECT" -c Release --nologo -o "$BUILD_DIR"

# Invoke the CLI and normalize localized System.CommandLine section headers to
# English so the generated docs are identical regardless of build-machine locale.
cli_help() {
    dotnet "$CLI_DLL" "$@" --help 2>/dev/null \
        | sed -e 's/^Uso:/Usage:/' \
              -e 's/^Opções:/Options:/' \
              -e 's/^Comandos:/Commands:/' \
              -e 's/^Argumentos:/Arguments:/' \
              -e 's/^Mostrar informações de versão/Show version information/'
}

mkdir -p "$REFERENCE_DIR"

# The CLI reference pages are listed in the manual sidebar docs/manual/toc.yml, so this
# script only (re)generates the Markdown pages and does not write a per-folder
# toc.yml.

for entry in "${CLI_GROUPS[@]}"; do
    IFS='|' read -r group title subs <<< "$entry"

    page="$REFERENCE_DIR/$group.md"
    echo "Generating $page"

    {
        echo "# $title"
        echo
        echo "Command reference for \`fargo $group\`, generated from the CLI's help output."
        echo
        echo "## \`fargo $group\`"
        echo
        echo '```text'
        cli_help "$group"
        echo '```'
        echo

        for sub in $subs; do
            echo "## \`fargo $group $sub\`"
            echo
            echo '```text'
            cli_help "$group" "$sub"
            echo '```'
            echo
        done
    } > "$page"
done

echo "Done. CLI reference written to $REFERENCE_DIR."
