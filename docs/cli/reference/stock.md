# Stock

Command reference for `fargo stock`, generated from the CLI's help output.

## `fargo stock`

```text
Description:
  Record and list the stock of event-tracked articles. Each event belongs to the container that holds the stock, so reading it needs access to that container; list them with 'fargo stock list'. Events are append-only: the API never edits or deletes them; only event retention, when set, compacts old ones into opening balances.

Usage:
  fargo stock [command] [options]

Options:
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

Commands:
  add          Add stock of an event-tracked article to a container (a StockAdded event of
               the container).
  
               Event-based stock is not unit-tracked, so one event can add many units. With
               --enforce-max-mass and --enforce-max-volume the event is refused when the
               container would exceed its maximum mass or volume. Requires the "create item"
               permission. Prints the recorded event's GUID.
  
               Example:
                 fargo stock add --article 11111111-1111-1111-1111-111111111111 --quantity 100 --container 22222222-2222-2222-2222-222222222222
  remove       Remove stock of an event-tracked article from a container for good (a
               StockRemoved event of the container).
  
               Event-based stock is not unit-tracked, so you say how much left and from
               where. Lost stock that may come back is recorded with 'fargo stock lost'
               instead. Requires the "create item" permission. Prints the recorded event's
               GUID.
  
               Example:
                 fargo stock remove --article 11111111-1111-1111-1111-111111111111 --quantity 10 --container 22222222-2222-2222-2222-222222222222
  move         Move stock of an event-tracked article from one container to another, which
               can be nested inside the first.
  
               The move is two events saved together: a StockMovedTo event of --from and a
               StockMovedFrom event of --to, joined by one correlation. You need access to
               both containers. With --enforce-max-mass and --enforce-max-volume the move is
               refused when --to would exceed its maximum. Requires the "create item"
               permission. Prints the correlation GUID; list both events with
               'fargo stock list --correlation <guid>'.
  
               Example:
                 fargo stock move --article 11111111-1111-1111-1111-111111111111 --quantity 5 --from 22222222-2222-2222-2222-222222222222 --to 33333333-3333-3333-3333-333333333333
  lost         Mark stock of an event-tracked article lost in a container (a StockLost event
               of the container). Like a removal it leaves the container's stock, and unlike
               a removal it can come back with 'fargo stock found'.
  
               Requires the "mark item lost" permission. Prints the recorded event's GUID.
  
               Example:
                 fargo stock lost --article 11111111-1111-1111-1111-111111111111 --quantity 100 --container 22222222-2222-2222-2222-222222222222
  found        Mark lost stock of an event-tracked article found in a container (a
               StockFound event of the container). It is the opposite of
               'fargo stock lost'.
  
               With --enforce-max-mass and --enforce-max-volume the event is refused when the
               container would exceed its maximum mass or volume. Requires the "mark item
               lost" permission. Prints the recorded event's GUID.
  
               Example:
                 fargo stock found --article 11111111-1111-1111-1111-111111111111 --quantity 100 --container 22222222-2222-2222-2222-222222222222
  assemble     Assemble whole kits of an event-tracked kit or pack, in one container.
  
               The components are consumed and the kit is produced, all inside --container:
               a StockConsumed event for each component and a StockProduced event for the
               kit, joined by one correlation. It is refused when the container holds too
               little of a component. Event-based stock is not unit-tracked, so --quantity can
               assemble many kits at once. With --enforce-max-mass and --enforce-max-volume
               the request is refused when the container would exceed its maximum. Requires
               the "assemble article" permission. An entity-tracked kit is assembled with
               'fargo item assemble' instead. Prints the correlation GUID.
  
               Example:
                 fargo stock assemble --article 11111111-1111-1111-1111-111111111111 --quantity 5 --container 22222222-2222-2222-2222-222222222222
  disassemble  Disassemble whole kits of an event-tracked kit or pack, in one container.
  
               The kit is consumed and its components are produced, all inside --container:
               a StockConsumed event for the kit and a StockProduced event for each
               component, joined by one correlation. It is refused when the container holds
               too few kits or a component article is inactive. With --enforce-max-mass and
               --enforce-max-volume the request is refused when the container would exceed
               its maximum. Requires the "assemble article" permission. An entity-tracked kit
               is disassembled with 'fargo item disassemble' instead. Prints the correlation
               GUID.
  
               Example:
                 fargo stock disassemble --article 11111111-1111-1111-1111-111111111111 --quantity 2 --container 22222222-2222-2222-2222-222222222222
  list         List stock events as a table.
  
               Stock events (StockAdded, StockRemoved, StockMovedTo, StockMovedFrom,
               StockLost, StockFound, StockConsumed, StockProduced, StockOpeningBalance)
               belong to a container: CONTAINER is the container, with the ARTICLE, the
               QUANTITY and the EFFECT on the container's own stock. A move is a
               StockMovedTo of the origin and a StockMovedFrom of the destination with one
               CORRELATION; filter by it to see the events of one operation you can access.
               An entity item counts as a quantity of 1. Record stock with
               'fargo stock add', 'remove', 'move', 'lost', 'found', 'assemble' and
               'disassemble'.
  
               The events belong to their container and are deleted with it, so there is no
               deletion event. Results can be filtered by container, article, correlation,
               event type, actor, and time period. Requires the "read item events"
               permission; only events of containers you can access are returned.
  
               By default the list is paged interactively: a page of entries is shown
               and you can press 'n' for the next page, 'p' for the previous page, or
               'q' to quit (press Enter after the key). Passing --page or --limit
               switches to a single, non-interactive fetch of exactly that page.
  
               Examples:
                 fargo stock list
                 fargo stock list --container 22222222-2222-2222-2222-222222222222
                 fargo stock list --article 11111111-1111-1111-1111-111111111111
                 fargo stock list --correlation 33333333-3333-3333-3333-333333333333
                 fargo stock list --type 1 --from 2026-03-01T00:00:00Z
                 fargo stock list --sort -occurredat --limit 20

```

## `fargo stock add`

```text
Description:
  Add stock of an event-tracked article to a container (a StockAdded event of
  the container).
  
  Event-based stock is not unit-tracked, so one event can add many units. With
  --enforce-max-mass and --enforce-max-volume the event is refused when the
  container would exceed its maximum mass or volume. Requires the "create item"
  permission. Prints the recorded event's GUID.
  
  Example:
    fargo stock add --article 11111111-1111-1111-1111-111111111111 --quantity 100 --container 22222222-2222-2222-2222-222222222222

Usage:
  fargo stock add [options]

Options:
  --article <article> (REQUIRED)       GUID of the event-tracked article.
  --quantity <quantity> (REQUIRED)     The strictly positive quantity added.
  --container <container> (REQUIRED)   GUID of the container the stock is added to.
  --at <at>                            Instant (ISO 8601 UTC) at which the stock was added. Defaults to now.
  --enforce-max-mass                   Reject the request when the destination container would exceed its maximum mass. Off by default: without it the container can end up over its maximum.
  --enforce-max-volume                 Reject the request when the destination container would exceed its maximum volume, the volumes of what is directly inside it. Off by default: without it the container can end up over its maximum.
  --idempotency-key <idempotency-key>  A GUID that makes the request safe to retry: sending the same key again returns the first result instead of repeating it. Use a new key for a different request. A new key is generated when omitted.
  --username <username>                Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>                Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help                       Show help and usage information
  --api-server <api-server>            The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose                        Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo stock remove`

```text
Description:
  Remove stock of an event-tracked article from a container for good (a
  StockRemoved event of the container).
  
  Event-based stock is not unit-tracked, so you say how much left and from
  where. Lost stock that may come back is recorded with 'fargo stock lost'
  instead. Requires the "create item" permission. Prints the recorded event's
  GUID.
  
  Example:
    fargo stock remove --article 11111111-1111-1111-1111-111111111111 --quantity 10 --container 22222222-2222-2222-2222-222222222222

Usage:
  fargo stock remove [options]

Options:
  --article <article> (REQUIRED)       GUID of the event-tracked article.
  --quantity <quantity> (REQUIRED)     The strictly positive quantity removed.
  --container <container> (REQUIRED)   GUID of the container the stock is removed from.
  --at <at>                            Instant (ISO 8601 UTC) at which the stock was removed. Defaults to now.
  --idempotency-key <idempotency-key>  A GUID that makes the request safe to retry: sending the same key again returns the first result instead of repeating it. Use a new key for a different request. A new key is generated when omitted.
  --username <username>                Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>                Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help                       Show help and usage information
  --api-server <api-server>            The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose                        Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo stock move`

```text
Description:
  Move stock of an event-tracked article from one container to another, which
  can be nested inside the first.
  
  The move is two events saved together: a StockMovedTo event of --from and a
  StockMovedFrom event of --to, joined by one correlation. You need access to
  both containers. With --enforce-max-mass and --enforce-max-volume the move is
  refused when --to would exceed its maximum. Requires the "create item"
  permission. Prints the correlation GUID; list both events with
  'fargo stock list --correlation <guid>'.
  
  Example:
    fargo stock move --article 11111111-1111-1111-1111-111111111111 --quantity 5 --from 22222222-2222-2222-2222-222222222222 --to 33333333-3333-3333-3333-333333333333

Usage:
  fargo stock move [options]

Options:
  --article <article> (REQUIRED)       GUID of the event-tracked article being moved.
  --quantity <quantity> (REQUIRED)     The strictly positive quantity moved.
  --from <from> (REQUIRED)             GUID of the container the stock is moved from.
  --to <to> (REQUIRED)                 GUID of the container the stock is moved to.
  --at <at>                            Instant (ISO 8601 UTC) at which the stock was moved. Defaults to now.
  --enforce-max-mass                   Reject the request when the destination container would exceed its maximum mass. Off by default: without it the container can end up over its maximum.
  --enforce-max-volume                 Reject the request when the destination container would exceed its maximum volume, the volumes of what is directly inside it. Off by default: without it the container can end up over its maximum.
  --idempotency-key <idempotency-key>  A GUID that makes the request safe to retry: sending the same key again returns the first result instead of repeating it. Use a new key for a different request. A new key is generated when omitted.
  --username <username>                Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>                Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help                       Show help and usage information
  --api-server <api-server>            The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose                        Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo stock lost`

```text
Description:
  Mark stock of an event-tracked article lost in a container (a StockLost event
  of the container). Like a removal it leaves the container's stock, and unlike
  a removal it can come back with 'fargo stock found'.
  
  Requires the "mark item lost" permission. Prints the recorded event's GUID.
  
  Example:
    fargo stock lost --article 11111111-1111-1111-1111-111111111111 --quantity 100 --container 22222222-2222-2222-2222-222222222222

Usage:
  fargo stock lost [options]

Options:
  --article <article> (REQUIRED)       GUID of the event-tracked article.
  --quantity <quantity> (REQUIRED)     The strictly positive quantity lost.
  --container <container> (REQUIRED)   GUID of the container the stock was lost in.
  --at <at>                            Instant (ISO 8601 UTC) at which the stock was lost. Defaults to now.
  --idempotency-key <idempotency-key>  A GUID that makes the request safe to retry: sending the same key again returns the first result instead of repeating it. Use a new key for a different request. A new key is generated when omitted.
  --username <username>                Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>                Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help                       Show help and usage information
  --api-server <api-server>            The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose                        Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo stock found`

```text
Description:
  Mark lost stock of an event-tracked article found in a container (a
  StockFound event of the container). It is the opposite of
  'fargo stock lost'.
  
  With --enforce-max-mass and --enforce-max-volume the event is refused when the
  container would exceed its maximum mass or volume. Requires the "mark item
  lost" permission. Prints the recorded event's GUID.
  
  Example:
    fargo stock found --article 11111111-1111-1111-1111-111111111111 --quantity 100 --container 22222222-2222-2222-2222-222222222222

Usage:
  fargo stock found [options]

Options:
  --article <article> (REQUIRED)       GUID of the event-tracked article.
  --quantity <quantity> (REQUIRED)     The strictly positive quantity found.
  --container <container> (REQUIRED)   GUID of the container the stock was found in.
  --at <at>                            Instant (ISO 8601 UTC) at which the stock was found. Defaults to now.
  --enforce-max-mass                   Reject the request when the destination container would exceed its maximum mass. Off by default: without it the container can end up over its maximum.
  --enforce-max-volume                 Reject the request when the destination container would exceed its maximum volume, the volumes of what is directly inside it. Off by default: without it the container can end up over its maximum.
  --idempotency-key <idempotency-key>  A GUID that makes the request safe to retry: sending the same key again returns the first result instead of repeating it. Use a new key for a different request. A new key is generated when omitted.
  --username <username>                Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>                Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help                       Show help and usage information
  --api-server <api-server>            The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose                        Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo stock assemble`

```text
Description:
  Assemble whole kits of an event-tracked kit or pack, in one container.
  
  The components are consumed and the kit is produced, all inside --container:
  a StockConsumed event for each component and a StockProduced event for the
  kit, joined by one correlation. It is refused when the container holds too
  little of a component. Event-based stock is not unit-tracked, so --quantity can
  assemble many kits at once. With --enforce-max-mass and --enforce-max-volume
  the request is refused when the container would exceed its maximum. Requires
  the "assemble article" permission. An entity-tracked kit is assembled with
  'fargo item assemble' instead. Prints the correlation GUID.
  
  Example:
    fargo stock assemble --article 11111111-1111-1111-1111-111111111111 --quantity 5 --container 22222222-2222-2222-2222-222222222222

Usage:
  fargo stock assemble [options]

Options:
  --article <article> (REQUIRED)       GUID of the event-tracked kit or pack article.
  --quantity <quantity> (REQUIRED)     Number of kits to assemble.
  --container <container> (REQUIRED)   GUID of the container the kits are assembled in.
  --at <at>                            Instant (ISO 8601 UTC) at which the kits were assembled. Defaults to now.
  --enforce-max-mass                   Reject the request when the destination container would exceed its maximum mass. Off by default: without it the container can end up over its maximum.
  --enforce-max-volume                 Reject the request when the destination container would exceed its maximum volume, the volumes of what is directly inside it. Off by default: without it the container can end up over its maximum.
  --idempotency-key <idempotency-key>  A GUID that makes the request safe to retry: sending the same key again returns the first result instead of repeating it. Use a new key for a different request. A new key is generated when omitted.
  --username <username>                Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>                Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help                       Show help and usage information
  --api-server <api-server>            The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose                        Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo stock disassemble`

```text
Description:
  Disassemble whole kits of an event-tracked kit or pack, in one container.
  
  The kit is consumed and its components are produced, all inside --container:
  a StockConsumed event for the kit and a StockProduced event for each
  component, joined by one correlation. It is refused when the container holds
  too few kits or a component article is inactive. With --enforce-max-mass and
  --enforce-max-volume the request is refused when the container would exceed
  its maximum. Requires the "assemble article" permission. An entity-tracked kit
  is disassembled with 'fargo item disassemble' instead. Prints the correlation
  GUID.
  
  Example:
    fargo stock disassemble --article 11111111-1111-1111-1111-111111111111 --quantity 2 --container 22222222-2222-2222-2222-222222222222

Usage:
  fargo stock disassemble [options]

Options:
  --article <article> (REQUIRED)       GUID of the event-tracked kit or pack article.
  --quantity <quantity> (REQUIRED)     Number of kits to disassemble.
  --container <container> (REQUIRED)   GUID of the container the kits are disassembled in.
  --at <at>                            Instant (ISO 8601 UTC) at which the kits were disassembled. Defaults to now.
  --enforce-max-mass                   Reject the request when the destination container would exceed its maximum mass. Off by default: without it the container can end up over its maximum.
  --enforce-max-volume                 Reject the request when the destination container would exceed its maximum volume, the volumes of what is directly inside it. Off by default: without it the container can end up over its maximum.
  --idempotency-key <idempotency-key>  A GUID that makes the request safe to retry: sending the same key again returns the first result instead of repeating it. Use a new key for a different request. A new key is generated when omitted.
  --username <username>                Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>                Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help                       Show help and usage information
  --api-server <api-server>            The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose                        Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo stock list`

```text
Description:
  List stock events as a table.
  
  Stock events (StockAdded, StockRemoved, StockMovedTo, StockMovedFrom,
  StockLost, StockFound, StockConsumed, StockProduced, StockOpeningBalance)
  belong to a container: CONTAINER is the container, with the ARTICLE, the
  QUANTITY and the EFFECT on the container's own stock. A move is a
  StockMovedTo of the origin and a StockMovedFrom of the destination with one
  CORRELATION; filter by it to see the events of one operation you can access.
  An entity item counts as a quantity of 1. Record stock with
  'fargo stock add', 'remove', 'move', 'lost', 'found', 'assemble' and
  'disassemble'.
  
  The events belong to their container and are deleted with it, so there is no
  deletion event. Results can be filtered by container, article, correlation,
  event type, actor, and time period. Requires the "read item events"
  permission; only events of containers you can access are returned.
  
  By default the list is paged interactively: a page of entries is shown
  and you can press 'n' for the next page, 'p' for the previous page, or
  'q' to quit (press Enter after the key). Passing --page or --limit
  switches to a single, non-interactive fetch of exactly that page.
  
  Examples:
    fargo stock list
    fargo stock list --container 22222222-2222-2222-2222-222222222222
    fargo stock list --article 11111111-1111-1111-1111-111111111111
    fargo stock list --correlation 33333333-3333-3333-3333-333333333333
    fargo stock list --type 1 --from 2026-03-01T00:00:00Z
    fargo stock list --sort -occurredat --limit 20

Usage:
  fargo stock list [options]

Options:
  --container <container>      Only show events of this container GUID.
  --article <article>          Only show events of this article GUID.
  --correlation <correlation>  Only show the events of one operation: the halves of a stock move, or a kit assembly.
  --type <type>                Only show events of this type id (see 'fargo metadata stock-event-types').
  --actor <actor>              Only show events caused by this actor GUID. Opening balances are caused by the system actor.
  --from <from>                Only show events at or after this instant (ISO 8601 UTC).
  --to <to>                    Only show events at or before this instant (ISO 8601 UTC).
  --page <page>                Page number to retrieve (starts at 1). Disables interactive paging.
  --limit <limit>              Maximum number of events per page. Disables interactive paging.
  --sort <sort>                Sort field, optionally prefixed with '-' for descending (e.g. -occurredat). Fields: occurredat, stockeventtype, containerguid. Default: occurredat.
  --username <username>        Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>        Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help               Show help and usage information
  --api-server <api-server>    The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose                Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

