# Audit

Command reference for `fargo audit`, generated from the CLI's help output.

## `fargo audit`

```text
Description:
  View audit logs - a record of actions performed in the system.

Usage:
  fargo audit [command] [options]

Options:
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

Commands:
  list        List audit log entries as a table, newest first.
  
              Each row shows who (actor) executed which command, and when. Audit logs
              belong to the actor that executed the command and are deleted with it.
              Requires the "read audit logs" permission.
  
              By default the list is paged interactively: a page of entries is shown
              and you can press 'n' for the next page, 'p' for the previous page, or
              'q' to quit (press Enter after the key). Passing --page or --limit
              switches to a single, non-interactive fetch of exactly that page.
  
              Examples:
                fargo audit list
                fargo audit list --sort occurredat
                fargo audit list --actor 11111111-1111-1111-1111-111111111111 --source 1
                fargo audit list --page 2
                fargo audit list --page 1 --limit 50
  get <guid>  Show a single audit log by GUID, including its metadata.
  
              Examples:
                fargo audit get 809434f3-c3b6-4f74-ad15-74e41d26468e

```

## `fargo audit list`

```text
Description:
  List audit log entries as a table, newest first.
  
  Each row shows who (actor) executed which command, and when. Audit logs
  belong to the actor that executed the command and are deleted with it.
  Requires the "read audit logs" permission.
  
  By default the list is paged interactively: a page of entries is shown
  and you can press 'n' for the next page, 'p' for the previous page, or
  'q' to quit (press Enter after the key). Passing --page or --limit
  switches to a single, non-interactive fetch of exactly that page.
  
  Examples:
    fargo audit list
    fargo audit list --sort occurredat
    fargo audit list --actor 11111111-1111-1111-1111-111111111111 --source 1
    fargo audit list --page 2
    fargo audit list --page 1 --limit 50

Usage:
  fargo audit list [options]

Options:
  --page <page>              Page number to retrieve (starts at 1). Disables interactive paging.
  --limit <limit>            Maximum number of audit entries per page. Disables interactive paging.
  --sort <sort>              Sort field, optionally prefixed with '-' for descending (e.g. occurredat, -actorguid). Fields: occurredat, actorguid, auditlogtype. Default: -occurredat.
  --actor <actor>            Only show audit logs of this actor GUID.
  --actor-type <actor-type>  Only show audit logs of actors of this type (1 = user, 2 = service account).
  --type <type>              Only show audit logs of this audit log type id (one per command; see 'fargo metadata audit-log-types').
  --source <source>          Only show audit logs from this source type id (see 'fargo metadata audit-source-types').
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo audit get`

```text
Description:
  Show a single audit log by GUID, including its metadata.
  
  Examples:
    fargo audit get 809434f3-c3b6-4f74-ad15-74e41d26468e

Usage:
  fargo audit get <guid> [options]

Arguments:
  <guid>  The audit log GUID.

Options:
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

