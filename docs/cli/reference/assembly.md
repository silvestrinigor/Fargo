# Assembly

Command reference for `fargo assembly`, generated from the CLI's help output.

## `fargo assembly`

```text
Description:
  Query assemblies - the record of each kit or pack assemble and disassemble operation. Create them with 'article assemble' and 'article disassemble'.

Usage:
  fargo assembly [command] [options]

Options:
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

Commands:
  list        List assemblies and disassemblies as a table.
  
              Results can be filtered by article, direction and time period. Requires the
              "read article item events" permission; only assemblies of articles you can
              access are returned.
  
              By default the list is paged interactively: press 'n' for the next page, 'p'
              for the previous page, or 'q' to quit (press Enter after the key). Passing
              --page or --limit switches to a single, non-interactive fetch of that page.
  
              Examples:
                fargo assembly list
                fargo assembly list --article 11111111-1111-1111-1111-111111111111
                fargo assembly list --direction 2 --from 2026-01-01T00:00:00Z
                fargo assembly list --sort -occurredat
  get <guid>  Show a single assembly or disassembly operation.
  
              The stock events and items it recorded carry its GUID as their operation.
              Requires the "read article item events" permission.
  
              Example:
                fargo assembly get 44444444-4444-4444-4444-444444444444

```

## `fargo assembly list`

```text
Description:
  List assemblies and disassemblies as a table.
  
  Results can be filtered by article, direction and time period. Requires the
  "read article item events" permission; only assemblies of articles you can
  access are returned.
  
  By default the list is paged interactively: press 'n' for the next page, 'p'
  for the previous page, or 'q' to quit (press Enter after the key). Passing
  --page or --limit switches to a single, non-interactive fetch of that page.
  
  Examples:
    fargo assembly list
    fargo assembly list --article 11111111-1111-1111-1111-111111111111
    fargo assembly list --direction 2 --from 2026-01-01T00:00:00Z
    fargo assembly list --sort -occurredat

Usage:
  fargo assembly list [options]

Options:
  --article <article>        Only show assemblies of this kit or pack article GUID.
  --direction <direction>    Only show this direction (1 = assemble, 2 = disassemble).
  --from <from>              Only show assemblies at or after this instant (ISO 8601 UTC).
  --to <to>                  Only show assemblies at or before this instant (ISO 8601 UTC).
  --page <page>              Page number to retrieve (starts at 1). Disables interactive paging.
  --limit <limit>            Maximum number of assemblies per page. Disables interactive paging.
  --sort <sort>              Sort field, optionally prefixed with '-' for descending (e.g. -occurredat). Fields: occurredat, articleguid, direction. Default: occurredat.
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo assembly get`

```text
Description:
  Show a single assembly or disassembly operation.
  
  The stock events and items it recorded carry its GUID as their operation.
  Requires the "read article item events" permission.
  
  Example:
    fargo assembly get 44444444-4444-4444-4444-444444444444

Usage:
  fargo assembly get <guid> [options]

Arguments:
  <guid>  The assembly GUID.

Options:
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

