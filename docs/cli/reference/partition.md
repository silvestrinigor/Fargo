# Partition

Command reference for `fargo partition`, generated from the CLI's help output.

## `fargo partition`

```text
Description:
  Manage partitions - the hierarchy used to scope and group data.

Usage:
  fargo partition [command] [options]

Options:
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

Commands:
  list               List partitions as a table.
  
                     By default the list is paged interactively: a page of partitions is
                     shown and you can press 'n' for the next page, 'p' for the previous
                     page, or 'q' to quit (press Enter after the key). Passing --page or
                     --limit switches to a single, non-interactive fetch of exactly that
                     page.
  
                     Examples:
                       fargo partition list
                       fargo partition list --page 2
                       fargo partition list --page 1 --limit 50
                       fargo partition list --partitions 00000000-0000-0000-0000-000000000001
  tree               Show partitions as a tree: child partitions nested under their parent.
  
                     Each line is tagged with its type ([partition]). Partitions with no
                     parent (or whose parent is not visible) appear at the root level.
  
                     Examples:
                       fargo partition tree
  get <guid>         Show the full details of a single partition.
  
                     Examples:
                       fargo partition get 00000000-0000-0000-0000-000000000001
  create             Create a new partition, optionally nested under a parent.
  
                     When --parent is omitted, the partition is created under the global
                     partition (if you have access to it); otherwise you must supply a
                     parent partition you can access.
  
                     Examples:
                       fargo partition create --name "Warehouse A"
                       fargo partition create --name "Aisle 1" --parent 00000000-0000-0000-0000-000000000001
  update <guid>      Update the name or description of an existing partition. Only the options you pass are changed.
  
                     To move a partition under another parent, use 'set-parent'.
  
                     Examples:
                       fargo partition update 00000000-0000-0000-0000-000000000002 --name "Warehouse A"
                       fargo partition update 00000000-0000-0000-0000-000000000002 --description "Main warehouse"
  set-parent <guid>  Move a partition under another parent.
  
                     This changes who can access the partition. A partition always has a parent,
                     so it can be moved but not detached. This is a separate operation from update
                     and requires the ChangePartitionParent permission.
  
                     Examples:
                       fargo partition set-parent 00000000-0000-0000-0000-000000000002 --parent 00000000-0000-0000-0000-000000000001
  events             List partition events as a table.
  
                     Partition events are the history of what happened to partitions:
                     created, edited, or parent changed.
                     An edit lists the names of the fields that changed, never their values.
                     The events belong to their partition and are deleted with it, so there is no deletion event.
                     Results can be filtered by partition, event type, actor, and time period.
                     Requires the "read partition events" permission; only events of partitions you
                     can access are returned.
  
                     By default the list is paged interactively: a page of entries is shown
                     and you can press 'n' for the next page, 'p' for the previous page, or
                     'q' to quit (press Enter after the key). Passing --page or --limit
                     switches to a single, non-interactive fetch of exactly that page.
  
                     Examples:
                       fargo partition events
                       fargo partition events --partition 11111111-1111-1111-1111-111111111111
                       fargo partition events --type 2 --actor 22222222-2222-2222-2222-222222222222
                       fargo partition events --sort -occurredat --limit 20
  delete <guid>      Delete a partition by GUID.
  
                     Examples:
                       fargo partition delete 00000000-0000-0000-0000-000000000002

```

## `fargo partition list`

```text
Description:
  List partitions as a table.
  
  By default the list is paged interactively: a page of partitions is
  shown and you can press 'n' for the next page, 'p' for the previous
  page, or 'q' to quit (press Enter after the key). Passing --page or
  --limit switches to a single, non-interactive fetch of exactly that
  page.
  
  Examples:
    fargo partition list
    fargo partition list --page 2
    fargo partition list --page 1 --limit 50
    fargo partition list --partitions 00000000-0000-0000-0000-000000000001

Usage:
  fargo partition list [options]

Options:
  --page <page>              Page number to retrieve (starts at 1). Disables interactive paging.
  --limit <limit>            Maximum number of partitions per page. Disables interactive paging.
  --sort <sort>              Sort field, optionally prefixed with '-' for descending (e.g. -name). Fields: guid, name, description.
  --search <search>          Case-insensitive text to match against the partition name or description.
  --partitions <partitions>  Only show partitions under these parent GUIDs (space-separated).
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo partition tree`

```text
Description:
  Show partitions as a tree: child partitions nested under their parent.
  
  Each line is tagged with its type ([partition]). Partitions with no
  parent (or whose parent is not visible) appear at the root level.
  
  Examples:
    fargo partition tree

Usage:
  fargo partition tree [options]

Options:
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo partition get`

```text
Description:
  Show the full details of a single partition.
  
  Examples:
    fargo partition get 00000000-0000-0000-0000-000000000001

Usage:
  fargo partition get <guid> [options]

Arguments:
  <guid>  The partition GUID.

Options:
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo partition create`

```text
Description:
  Create a new partition, optionally nested under a parent.
  
  When --parent is omitted, the partition is created under the global
  partition (if you have access to it); otherwise you must supply a
  parent partition you can access.
  
  Examples:
    fargo partition create --name "Warehouse A"
    fargo partition create --name "Aisle 1" --parent 00000000-0000-0000-0000-000000000001

Usage:
  fargo partition create [options]

Options:
  --name <name> (REQUIRED)   Name of the partition.
  --parent <parent>          GUID of the parent partition.
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo partition update`

```text
Description:
  Update the name or description of an existing partition. Only the options you pass are changed.
  
  To move a partition under another parent, use 'set-parent'.
  
  Examples:
    fargo partition update 00000000-0000-0000-0000-000000000002 --name "Warehouse A"
    fargo partition update 00000000-0000-0000-0000-000000000002 --description "Main warehouse"

Usage:
  fargo partition update <guid> [options]

Arguments:
  <guid>  The partition GUID.

Options:
  --name <name>                New name.
  --description <description>  New description.
  --username <username>        Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>        Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help               Show help and usage information
  --api-server <api-server>    The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose                Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo partition set-parent`

```text
Description:
  Move a partition under another parent.
  
  This changes who can access the partition. A partition always has a parent,
  so it can be moved but not detached. This is a separate operation from update
  and requires the ChangePartitionParent permission.
  
  Examples:
    fargo partition set-parent 00000000-0000-0000-0000-000000000002 --parent 00000000-0000-0000-0000-000000000001

Usage:
  fargo partition set-parent <guid> [options]

Arguments:
  <guid>  The partition GUID.

Options:
  --parent <parent> (REQUIRED)  GUID of the new parent partition.
  --username <username>         Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>         Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help                Show help and usage information
  --api-server <api-server>     The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose                 Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo partition events`

```text
Description:
  List partition events as a table.
  
  Partition events are the history of what happened to partitions:
  created, edited, or parent changed.
  An edit lists the names of the fields that changed, never their values.
  The events belong to their partition and are deleted with it, so there is no deletion event.
  Results can be filtered by partition, event type, actor, and time period.
  Requires the "read partition events" permission; only events of partitions you
  can access are returned.
  
  By default the list is paged interactively: a page of entries is shown
  and you can press 'n' for the next page, 'p' for the previous page, or
  'q' to quit (press Enter after the key). Passing --page or --limit
  switches to a single, non-interactive fetch of exactly that page.
  
  Examples:
    fargo partition events
    fargo partition events --partition 11111111-1111-1111-1111-111111111111
    fargo partition events --type 2 --actor 22222222-2222-2222-2222-222222222222
    fargo partition events --sort -occurredat --limit 20

Usage:
  fargo partition events [options]

Options:
  --partition <partition>    Only show events of this partition GUID.
  --type <type>              Only show events of this type id (see 'fargo metadata partition-event-types').
  --actor <actor>            Only show events caused by this actor GUID. Events keep the actor GUID after the actor is deleted.
  --from <from>              Only show events at or after this instant (ISO 8601 UTC).
  --to <to>                  Only show events at or before this instant (ISO 8601 UTC).
  --page <page>              Page number to retrieve (starts at 1). Disables interactive paging.
  --limit <limit>            Maximum number of events per page. Disables interactive paging.
  --sort <sort>              Sort field, optionally prefixed with '-' for descending (e.g. -occurredat). Fields: occurredat, partitioneventtype, partitionguid. Default: occurredat.
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo partition delete`

```text
Description:
  Delete a partition by GUID.
  
  Examples:
    fargo partition delete 00000000-0000-0000-0000-000000000002

Usage:
  fargo partition delete <guid> [options]

Arguments:
  <guid>  The partition GUID.

Options:
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

