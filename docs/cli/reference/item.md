# Item

Command reference for `fargo item`, generated from the CLI's help output.

## `fargo item`

```text
Description:
  Manage items - physical instances of articles and their locations.

Usage:
  fargo item [command] [options]

Options:
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

Commands:
  list                          List items as a table.
  
                                By default the list is paged interactively: a page of items is shown
                                and you can press 'n' for the next page, 'p' for the previous page, or
                                'q' to quit (press Enter after the key). Passing --page or --limit
                                switches to a single, non-interactive fetch of exactly that page.
  
                                Examples:
                                  fargo item list
                                  fargo item list --page 2
                                  fargo item list --page 1 --limit 50
                                  fargo item list --partitions 00000000-0000-0000-0000-000000000001
                                  fargo item list --status 2
                                  fargo item list --expires-before 2026-04-01T00:00:00Z --sort expiresat
  get <guid>                    Show the full details of a single item.
  
                                Examples:
                                  fargo item get 22222222-2222-2222-2222-222222222222
  create                        Create a new item (an instance of an article).
  
                                --produced-at gives the date the unit was produced, which is not the time it is
                                created here: the shelf life of its article counts from it. Without it the
                                item does not expire, and it cannot be given afterwards. It cannot be in the
                                future. --produced-now says the unit was produced when the item is created, and
                                uses the instant of the creation; it cannot be combined with --produced-at.
  
                                Examples:
                                  fargo item create --article 11111111-1111-1111-1111-111111111111
                                  fargo item create --article 11111111-1111-1111-1111-111111111111 --container 22222222-2222-2222-2222-222222222222
                                  fargo item create --article 11111111-1111-1111-1111-111111111111 --container 22222222-2222-2222-2222-222222222222 --enforce-max-mass
                                  fargo item create --article 11111111-1111-1111-1111-111111111111 --produced-at 2026-03-01T00:00:00Z
                                  fargo item create --article 11111111-1111-1111-1111-111111111111 --produced-now
                                  fargo item create --article 11111111-1111-1111-1111-111111111111 --idempotency-key 3f2b8c1e-9d4a-4b7e-8c2f-1a5d6e7f8091
  assemble                      Assemble one entity-tracked kit or pack item from its component items.
  
                                Pass --component-item once per item: exactly the set the kit definition
                                requires, with, for each component article, as many items as the kit needs,
                                no duplicates and nothing extra. Every component must be active and sit
                                directly inside one and the same container; the new kit item is created in
                                that container. Each component is consumed into the kit item, where it counts
                                as no stock and cannot change until the kit is disassembled.
  
                                --produced-at and --partition apply to the new kit item. With
                                --enforce-max-mass and --enforce-max-volume the request is refused when the
                                container would exceed its maximum once the kit replaces its components. An
                                event-tracked kit is assembled with "fargo item article-event assemble"
                                instead. Requires the "assemble article" permission. Prints the new kit
                                item's GUID.
  
                                Example:
                                  fargo item assemble --kit 11111111-1111-1111-1111-111111111111 --component-item 22222222-2222-2222-2222-222222222222 --component-item 33333333-3333-3333-3333-333333333333
  disassemble                   Take one entity-tracked kit or pack item apart into its components.
  
                                The kit item must be active and sit directly inside a container; its
                                components, restored or new, are placed in that same container and the kit
                                item is deleted. A kit item assembled in Fargo gets its consumed component
                                items back, active again; any other kit item (one received as a finished
                                kit, for example) gets new component items, so the component articles must be
                                active.
  
                                With --enforce-max-mass and --enforce-max-volume the request is refused when
                                the container would exceed its maximum once the components replace the kit. An
                                event-tracked kit is disassembled with "fargo item article-event disassemble"
                                instead. Requires the "assemble article" permission. Prints the component
                                item GUIDs.
  
                                Example:
                                  fargo item disassemble --kit-item 11111111-1111-1111-1111-111111111111
  set-partitions <guid>         Change the partitions of an item.
  
                                This is a separate operation from update and requires the ChangeItemPartitions
                                permission. You need access to every partition you touch.
  
                                Examples:
                                  fargo item set-partitions 22222222-2222-2222-2222-222222222222 --add 00000000-0000-0000-0000-000000000002
                                  fargo item set-partitions 22222222-2222-2222-2222-222222222222 --add 00000000-0000-0000-0000-000000000002 --remove 00000000-0000-0000-0000-000000000005
  move <guid>                   Place an item inside a container.
  
                                This is a separate operation from update and requires its own permission.
                                To move stock of an event-tracked article, use 'stock move' instead.
                                With --enforce-max-mass the move is refused when the destination would
                                exceed its maximum mass; a moved container weighs everything inside it.
  
                                Examples:
                                  fargo item move 22222222-2222-2222-2222-222222222222 --to 33333333-3333-3333-3333-333333333333
                                  fargo item move 22222222-2222-2222-2222-222222222222 --to 33333333-3333-3333-3333-333333333333 --enforce-max-mass
  remove-from-container <guid>  Remove an item from its current container.
  
                                This is a separate operation from update and requires its own permission.
  
                                Examples:
                                  fargo item remove-from-container 22222222-2222-2222-2222-222222222222
  lost <guid>                   Mark an item lost.
  
                                A lost item keeps its container and position but is counted as no stock
                                and takes no capacity, so it drops out of inventory, mass and volume. It
                                can still be moved, and finding it ('fargo item found') leaves it where it
                                is. Marking a lost item lost does nothing. Requires the "mark item lost"
                                permission. To record lost stock of an event-tracked article, use
                                'stock lost'.
  
                                Examples:
                                  fargo item lost 22222222-2222-2222-2222-222222222222
  found <guid>                  Mark a lost item found.
  
                                The item stays where it is; only its status changes back to active, so it
                                counts as stock again. Marking an item that is not lost found does nothing.
                                Requires the "mark item lost" permission.
  
                                Examples:
                                  fargo item found 22222222-2222-2222-2222-222222222222
  delete <guid>                 Delete an item by GUID.
  
                                Examples:
                                  fargo item delete 22222222-2222-2222-2222-222222222222
  location <guid>               Show where an item is located as a nested container tree, from the
                                outermost container inward to the item itself.
  
                                Pass --at to reconstruct the location as it was at a specific
                                instant, using the item's containment history, instead of the
                                current location.
  
                                Examples:
                                  fargo item location 22222222-2222-2222-2222-222222222222
                                  fargo item location 22222222-2222-2222-2222-222222222222 --at 2026-03-01T12:00:00Z
  moviments <guid>              Show the movement history for an item (when it changed containers).
  
                                Examples:
                                  fargo item moviments 22222222-2222-2222-2222-222222222222
  inventory <guid>              Show the article inventory contained inside a container item.
  
                                Pass --at to reconstruct the inventory as it was at a specific
                                instant, using the item containment history, instead of the current
                                inventory.
  
                                Examples:
                                  fargo item inventory 22222222-2222-2222-2222-222222222222
                                  fargo item inventory 22222222-2222-2222-2222-222222222222 --at 2026-03-01T12:00:00Z
  usage <guid>                  Show how much of its maximum mass a container item uses.
  
                                The mass counts everything inside the container, including the
                                containers nested in it. Items without a known mass count as zero,
                                and the output says when there are any. The figure is kept up to
                                date in the background; "Calculated at" is the age of the oldest
                                stored figure behind it.
  
                                Lost mass and lost volume are the lost items, lost event-tracked stock and, for
                                the mass, everything inside a lost container below this one. Lost stock takes no
                                capacity, so it is not part of the used figures.
  
                                Examples:
                                  fargo item usage 22222222-2222-2222-2222-222222222222
  item-events                   List item events as a table.
  
                                Item events are the history of items: created, moved, lost and found events
                                record the item entering or leaving a container (FROM and TO). An expired
                                event is recorded when the shelf life of the item ends. A capacity event is
                                recorded when the mass inside a container, nested containers included, moves
                                it into another capacity band against its maximum mass: none (below 50%),
                                half (50%), high (80%), critical (90%), reached (100%) or exceeded (above
                                100%). A partitions changed event is recorded when the partitions of an item
                                change.
  
                                An item event joined to the stock events of its containers shares a
                                CORRELATION with them; filter by it to see the events of one operation you
                                can access. The stock of containers is listed with 'fargo stock list'.
  
                                The events belong to their item and are deleted with it, so there is no
                                deletion event. Results can be filtered by item, correlation, event type,
                                actor, and time period. Requires the "read item events" permission; only
                                events of items you can access are returned.
  
                                By default the list is paged interactively: a page of entries is shown
                                and you can press 'n' for the next page, 'p' for the previous page, or
                                'q' to quit (press Enter after the key). Passing --page or --limit
                                switches to a single, non-interactive fetch of exactly that page.
  
                                Examples:
                                  fargo item item-events
                                  fargo item item-events --item 22222222-2222-2222-2222-222222222222
                                  fargo item item-events --correlation 33333333-3333-3333-3333-333333333333
                                  fargo item item-events --type 1 --from 2026-03-01T00:00:00Z
                                  fargo item item-events --sort -occurredat --limit 20

```

## `fargo item list`

```text
Description:
  List items as a table.
  
  By default the list is paged interactively: a page of items is shown
  and you can press 'n' for the next page, 'p' for the previous page, or
  'q' to quit (press Enter after the key). Passing --page or --limit
  switches to a single, non-interactive fetch of exactly that page.
  
  Examples:
    fargo item list
    fargo item list --page 2
    fargo item list --page 1 --limit 50
    fargo item list --partitions 00000000-0000-0000-0000-000000000001
    fargo item list --status 2
    fargo item list --expires-before 2026-04-01T00:00:00Z --sort expiresat

Usage:
  fargo item list [options]

Options:
  --page <page>                      Page number to retrieve (starts at 1). Disables interactive paging.
  --limit <limit>                    Maximum number of items per page. Disables interactive paging.
  --partitions <partitions>          Only show items under these partition GUIDs (space-separated).
  --sort <sort>                      Sort field, optionally prefixed with '-' for descending (e.g. -name). Fields: guid, article, parentcontainer, isfixed, expiresat.
  --search <search>                  Case-insensitive text to match against the item name. Items without a name never match.
  --status <status>                  Only show items with this status id: 1 active, 2 lost. A lost item is in no container.
  --article <article>                Only show items of this article GUID.
  --expires-before <expires-before>  Only show items that expire at or before this instant (ISO 8601 UTC). Use the current time for the items that already expired. An item without a production date, or whose article has no shelf life, never expires.
  --username <username>              Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>              Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help                     Show help and usage information
  --api-server <api-server>          The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose                      Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo item get`

```text
Description:
  Show the full details of a single item.
  
  Examples:
    fargo item get 22222222-2222-2222-2222-222222222222

Usage:
  fargo item get <guid> [options]

Arguments:
  <guid>  The item GUID.

Options:
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo item create`

```text
Description:
  Create a new item (an instance of an article).
  
  --produced-at gives the date the unit was produced, which is not the time it is
  created here: the shelf life of its article counts from it. Without it the
  item does not expire, and it cannot be given afterwards. It cannot be in the
  future. --produced-now says the unit was produced when the item is created, and
  uses the instant of the creation; it cannot be combined with --produced-at.
  
  Examples:
    fargo item create --article 11111111-1111-1111-1111-111111111111
    fargo item create --article 11111111-1111-1111-1111-111111111111 --container 22222222-2222-2222-2222-222222222222
    fargo item create --article 11111111-1111-1111-1111-111111111111 --container 22222222-2222-2222-2222-222222222222 --enforce-max-mass
    fargo item create --article 11111111-1111-1111-1111-111111111111 --produced-at 2026-03-01T00:00:00Z
    fargo item create --article 11111111-1111-1111-1111-111111111111 --produced-now
    fargo item create --article 11111111-1111-1111-1111-111111111111 --idempotency-key 3f2b8c1e-9d4a-4b7e-8c2f-1a5d6e7f8091

Usage:
  fargo item create [options]

Options:
  --article <article>                  GUID of the article this item is an instance of.
  --produced-at <produced-at>          When the unit was produced (ISO 8601 UTC, e.g. 2026-03-01T00:00:00Z). The shelf life of the article counts from it. Optional; it cannot be in the future.
  --produced-now                       The unit was produced when the item is created: its production date is the instant of the creation. Off by default. Cannot be combined with --produced-at.
  --container <container>              GUID of the parent container item.
  --partitions <partitions>            Partition GUIDs to associate (space-separated).
  --enforce-max-mass                   Reject the request when the destination container would exceed its maximum mass. Off by default: without it the container can end up over its maximum.
  --enforce-max-volume                 Reject the request when the destination container would exceed its maximum volume, the volumes of what is directly inside it. Off by default: without it the container can end up over its maximum.
  --idempotency-key <idempotency-key>  A GUID that makes the request safe to retry: sending the same key again returns the first result instead of repeating it. Use a new key for a different request. A new key is generated when omitted.
  --username <username>                Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>                Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help                       Show help and usage information
  --api-server <api-server>            The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose                        Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo item assemble`

```text
Description:
  Assemble one entity-tracked kit or pack item from its component items.
  
  Pass --component-item once per item: exactly the set the kit definition
  requires, with, for each component article, as many items as the kit needs,
  no duplicates and nothing extra. Every component must be active and sit
  directly inside one and the same container; the new kit item is created in
  that container. Each component is consumed into the kit item, where it counts
  as no stock and cannot change until the kit is disassembled.
  
  --produced-at and --partition apply to the new kit item. With
  --enforce-max-mass and --enforce-max-volume the request is refused when the
  container would exceed its maximum once the kit replaces its components. An
  event-tracked kit is assembled with "fargo item article-event assemble"
  instead. Requires the "assemble article" permission. Prints the new kit
  item's GUID.
  
  Example:
    fargo item assemble --kit 11111111-1111-1111-1111-111111111111 --component-item 22222222-2222-2222-2222-222222222222 --component-item 33333333-3333-3333-3333-333333333333

Usage:
  fargo item assemble [options]

Options:
  --kit <kit> (REQUIRED)                        GUID of the entity-tracked kit or pack article to build.
  --component-item <component-item> (REQUIRED)  A component item to consume. Repeat the option for each item the kit needs.
  --produced-at <produced-at>                   When the kit item was produced (ISO 8601 UTC). Its expiry is this instant plus the shelf life of the kit article.
  --partition <partition>                       A partition GUID for the new kit item. Repeat the option for each partition.
  --enforce-max-mass                            Reject the request when the destination container would exceed its maximum mass. Off by default: without it the container can end up over its maximum.
  --enforce-max-volume                          Reject the request when the destination container would exceed its maximum volume, the volumes of what is directly inside it. Off by default: without it the container can end up over its maximum.
  --idempotency-key <idempotency-key>           A GUID that makes the request safe to retry: sending the same key again returns the first result instead of repeating it. Use a new key for a different request. A new key is generated when omitted.
  --username <username>                         Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>                         Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help                                Show help and usage information
  --api-server <api-server>                     The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose                                 Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo item disassemble`

```text
Description:
  Take one entity-tracked kit or pack item apart into its components.
  
  The kit item must be active and sit directly inside a container; its
  components, restored or new, are placed in that same container and the kit
  item is deleted. A kit item assembled in Fargo gets its consumed component
  items back, active again; any other kit item (one received as a finished
  kit, for example) gets new component items, so the component articles must be
  active.
  
  With --enforce-max-mass and --enforce-max-volume the request is refused when
  the container would exceed its maximum once the components replace the kit. An
  event-tracked kit is disassembled with "fargo item article-event disassemble"
  instead. Requires the "assemble article" permission. Prints the component
  item GUIDs.
  
  Example:
    fargo item disassemble --kit-item 11111111-1111-1111-1111-111111111111

Usage:
  fargo item disassemble [options]

Options:
  --kit-item <kit-item> (REQUIRED)     GUID of the active, entity-tracked kit or pack item to take apart.
  --enforce-max-mass                   Reject the request when the destination container would exceed its maximum mass. Off by default: without it the container can end up over its maximum.
  --enforce-max-volume                 Reject the request when the destination container would exceed its maximum volume, the volumes of what is directly inside it. Off by default: without it the container can end up over its maximum.
  --idempotency-key <idempotency-key>  A GUID that makes the request safe to retry: sending the same key again returns the first result instead of repeating it. Use a new key for a different request. A new key is generated when omitted.
  --username <username>                Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>                Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help                       Show help and usage information
  --api-server <api-server>            The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose                        Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo item set-partitions`

```text
Description:
  Change the partitions of an item.
  
  This is a separate operation from update and requires the ChangeItemPartitions
  permission. You need access to every partition you touch.
  
  Examples:
    fargo item set-partitions 22222222-2222-2222-2222-222222222222 --add 00000000-0000-0000-0000-000000000002
    fargo item set-partitions 22222222-2222-2222-2222-222222222222 --add 00000000-0000-0000-0000-000000000002 --remove 00000000-0000-0000-0000-000000000005

Usage:
  fargo item set-partitions <guid> [options]

Arguments:
  <guid>  The an item GUID.

Options:
  --add <add>                Partition GUIDs to add (space-separated).
  --remove <remove>          Partition GUIDs to remove (space-separated).
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo item move`

```text
Description:
  Place an item inside a container.
  
  This is a separate operation from update and requires its own permission.
  To move stock of an event-tracked article, use 'stock move' instead.
  With --enforce-max-mass the move is refused when the destination would
  exceed its maximum mass; a moved container weighs everything inside it.
  
  Examples:
    fargo item move 22222222-2222-2222-2222-222222222222 --to 33333333-3333-3333-3333-333333333333
    fargo item move 22222222-2222-2222-2222-222222222222 --to 33333333-3333-3333-3333-333333333333 --enforce-max-mass

Usage:
  fargo item move <guid> [options]

Arguments:
  <guid>  The item GUID.

Options:
  --to <to> (REQUIRED)       GUID of the destination container item.
  --enforce-max-mass         Reject the request when the destination container would exceed its maximum mass. Off by default: without it the container can end up over its maximum.
  --enforce-max-volume       Reject the request when the destination container would exceed its maximum volume, the volumes of what is directly inside it. Off by default: without it the container can end up over its maximum.
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo item remove-from-container`

```text
Description:
  Remove an item from its current container.
  
  This is a separate operation from update and requires its own permission.
  
  Examples:
    fargo item remove-from-container 22222222-2222-2222-2222-222222222222

Usage:
  fargo item remove-from-container <guid> [options]

Arguments:
  <guid>  The item GUID.

Options:
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo item delete`

```text
Description:
  Delete an item by GUID.
  
  Examples:
    fargo item delete 22222222-2222-2222-2222-222222222222

Usage:
  fargo item delete <guid> [options]

Arguments:
  <guid>  The item GUID.

Options:
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo item location`

```text
Description:
  Show where an item is located as a nested container tree, from the
  outermost container inward to the item itself.
  
  Pass --at to reconstruct the location as it was at a specific
  instant, using the item's containment history, instead of the
  current location.
  
  Examples:
    fargo item location 22222222-2222-2222-2222-222222222222
    fargo item location 22222222-2222-2222-2222-222222222222 --at 2026-03-01T12:00:00Z

Usage:
  fargo item location <guid> [options]

Arguments:
  <guid>  The item GUID.

Options:
  --at <at>                  Instant (ISO 8601, e.g. 2026-03-01T12:00:00Z) at which to evaluate the location. Defaults to now.
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo item moviments`

```text
Description:
  Show the movement history for an item (when it changed containers).
  
  Examples:
    fargo item moviments 22222222-2222-2222-2222-222222222222

Usage:
  fargo item moviments <guid> [options]

Arguments:
  <guid>  The item GUID.

Options:
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo item inventory`

```text
Description:
  Show the article inventory contained inside a container item.
  
  Pass --at to reconstruct the inventory as it was at a specific
  instant, using the item containment history, instead of the current
  inventory.
  
  Examples:
    fargo item inventory 22222222-2222-2222-2222-222222222222
    fargo item inventory 22222222-2222-2222-2222-222222222222 --at 2026-03-01T12:00:00Z

Usage:
  fargo item inventory <guid> [options]

Arguments:
  <guid>  The container item GUID.

Options:
  --at <at>                  Instant (ISO 8601, e.g. 2026-03-01T12:00:00Z) at which to evaluate the inventory. Defaults to now.
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo item usage`

```text
Description:
  Show how much of its maximum mass a container item uses.
  
  The mass counts everything inside the container, including the
  containers nested in it. Items without a known mass count as zero,
  and the output says when there are any. The figure is kept up to
  date in the background; "Calculated at" is the age of the oldest
  stored figure behind it.
  
  Lost mass and lost volume are the lost items, lost event-tracked stock and, for
  the mass, everything inside a lost container below this one. Lost stock takes no
  capacity, so it is not part of the used figures.
  
  Examples:
    fargo item usage 22222222-2222-2222-2222-222222222222

Usage:
  fargo item usage <guid> [options]

Arguments:
  <guid>  The container item GUID.

Options:
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo item item-events`

```text
Description:
  List item events as a table.
  
  Item events are the history of items: created, moved, lost and found events
  record the item entering or leaving a container (FROM and TO). An expired
  event is recorded when the shelf life of the item ends. A capacity event is
  recorded when the mass inside a container, nested containers included, moves
  it into another capacity band against its maximum mass: none (below 50%),
  half (50%), high (80%), critical (90%), reached (100%) or exceeded (above
  100%). A partitions changed event is recorded when the partitions of an item
  change.
  
  An item event joined to the stock events of its containers shares a
  CORRELATION with them; filter by it to see the events of one operation you
  can access. The stock of containers is listed with 'fargo stock list'.
  
  The events belong to their item and are deleted with it, so there is no
  deletion event. Results can be filtered by item, correlation, event type,
  actor, and time period. Requires the "read item events" permission; only
  events of items you can access are returned.
  
  By default the list is paged interactively: a page of entries is shown
  and you can press 'n' for the next page, 'p' for the previous page, or
  'q' to quit (press Enter after the key). Passing --page or --limit
  switches to a single, non-interactive fetch of exactly that page.
  
  Examples:
    fargo item item-events
    fargo item item-events --item 22222222-2222-2222-2222-222222222222
    fargo item item-events --correlation 33333333-3333-3333-3333-333333333333
    fargo item item-events --type 1 --from 2026-03-01T00:00:00Z
    fargo item item-events --sort -occurredat --limit 20

Usage:
  fargo item item-events [options]

Options:
  --item <item>                Only show events of this item GUID.
  --correlation <correlation>  Only show the events of one operation: the halves of a stock move, or a kit assembly.
  --type <type>                Only show events of this type id (see 'fargo metadata item-event-types').
  --actor <actor>              Only show events caused by this actor GUID. Capacity events are caused by the system actor.
  --from <from>                Only show events at or after this instant (ISO 8601 UTC).
  --to <to>                    Only show events at or before this instant (ISO 8601 UTC).
  --page <page>                Page number to retrieve (starts at 1). Disables interactive paging.
  --limit <limit>              Maximum number of events per page. Disables interactive paging.
  --sort <sort>                Sort field, optionally prefixed with '-' for descending (e.g. -occurredat). Fields: occurredat, itemeventtype, itemguid. Default: occurredat.
  --username <username>        Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>        Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help               Show help and usage information
  --api-server <api-server>    The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose                Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo item lost`

```text
Description:
  Mark an item lost.
  
  A lost item keeps its container and position but is counted as no stock
  and takes no capacity, so it drops out of inventory, mass and volume. It
  can still be moved, and finding it ('fargo item found') leaves it where it
  is. Marking a lost item lost does nothing. Requires the "mark item lost"
  permission. To record lost stock of an event-tracked article, use
  'stock lost'.
  
  Examples:
    fargo item lost 22222222-2222-2222-2222-222222222222

Usage:
  fargo item lost <guid> [options]

Arguments:
  <guid>  The item GUID.

Options:
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo item found`

```text
Description:
  Mark a lost item found.
  
  The item stays where it is; only its status changes back to active, so it
  counts as stock again. Marking an item that is not lost found does nothing.
  Requires the "mark item lost" permission.
  
  Examples:
    fargo item found 22222222-2222-2222-2222-222222222222

Usage:
  fargo item found <guid> [options]

Arguments:
  <guid>  The item GUID.

Options:
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

