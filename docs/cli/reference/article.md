# Article

Command reference for `fargo article`, generated from the CLI's help output.

## `fargo article`

```text
Description:
  Manage articles - the catalog of product definitions.

Usage:
  fargo article [command] [options]

Options:
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

Commands:
  list                                 List articles as a table.
  
                                       By default the list is paged interactively: a page of articles is
                                       shown and you can press 'n' for the next page, 'p' for the previous
                                       page, or 'q' to quit (press Enter after the key). Passing --page or
                                       --limit switches to a single, non-interactive fetch of exactly that
                                       page.
  
                                       Examples:
                                         fargo article list
                                         fargo article list --page 2
                                         fargo article list --page 1 --limit 50
                                         fargo article list --partitions 00000000-0000-0000-0000-000000000001
    fargo article list --external-id 1234567890128
                                         fargo article list --external-id 1234567890128
  tree                                 Show articles as a tree: each variation and pack nested under the
                                       article it derives from.
  
                                       Each line is tagged with its type ([article], with a variation / pack
                                       / kit / container hint). Kits are not nested and always appear at the
                                       root level. Variations and packs whose source article is not visible
                                       also appear at the root level.
  
                                       Examples:
                                         fargo article tree
  get <guid>                           Show the full details of a single article.
  
                                       Examples:
                                         fargo article get 11111111-1111-1111-1111-111111111111
  get-by-external-id <external-id>     Look up a single article by its external id.
  
                                       The external id is the identifier another system uses for the article, such as a barcode.
  
                                       Examples:
                                         fargo article get-by-external-id 1234567890128
  inventory <guid>                     Show the inventory of an article: the active stock, the lost stock, and the
                                       mass and volume of each.
  
                                       Lost counts lost items, lost event-tracked stock, and everything inside a lost
                                       container below the container you ask about. The container you ask about is
                                       never considered lost, so a lost container shows its own contents as active.
                                       The mass and volume are the stock times the article's mass and volume, and are
                                       left out when the article has none.
  
                                       Pass --at to reconstruct the figures as they were at a specific instant,
                                       using the item containment history, instead of the current ones.
  
                                       Examples:
                                         fargo article inventory 11111111-1111-1111-1111-111111111111
                                         fargo article inventory 11111111-1111-1111-1111-111111111111 --include-descendants false
                                         fargo article inventory 11111111-1111-1111-1111-111111111111 --at 2026-03-01T12:00:00Z
  create                               Create a new article.
  
                                       The article type is inferred from the options you pass; you do not set
                                       it explicitly:
                                         - variation : --variation-from <guid>
                                         - pack      : --pack-from <guid> and/or --pack-quantity <n>
                                         - kit       : one or more --kit-component
                                         - container : --is-container
                                         - default   : none of the above
                                       These are mutually exclusive: combining options that imply different
                                       types (for example --variation-from with --pack-from) is an error.
  
                                       Measures are written as a number followed by a unit, e.g. '2.5kg' or
                                       '10cm'. Units are standard abbreviations (mass: g, kg, mg, lb, oz;
                                       length: mm, cm, m, in, ft). Kit components are written as
                                       '<article-guid>' or '<article-guid>:<quantity>' and may be repeated.
                                       Container allowed articles are written as
                                       '<article-guid>' or '<article-guid>:<max-quantity>' and may be
                                       repeated; when any are given, only those articles may be placed in
                                       the container. A max quantity is optional and only valid for an
                                       entity-tracked article.
  
                                       Examples:
                                         fargo article create --name "Widget"
                                         fargo article create --name "Widget" --mass 2.5kg --length-x 10cm --length-y 5cm --length-z 2cm
                                         fargo article create --name "Bundle" \
                                           --kit-component 11111111-1111-1111-1111-111111111111:2 \
                                           --kit-component 22222222-2222-2222-2222-222222222222
                                         fargo article create --name "Case" --is-container --container-max-mass 25kg
                                         fargo article create --name "Crate" --is-container \
                                           --allowed-article 11111111-1111-1111-1111-111111111111:10 \
                                           --allowed-article 22222222-2222-2222-2222-222222222222:5
                                         fargo article create --name "6-pack" \
                                           --pack-from 11111111-1111-1111-1111-111111111111 --pack-quantity 6
                                         fargo article create --name "Blue Widget" \
                                           --variation-from 11111111-1111-1111-1111-111111111111
                                         fargo article create --name "Widget" --unit-value-score 7
                                         fargo article create --name "Widget" --external-id 1234567890128
                                         fargo article create --name "Bulk sand" --tracking-mode event
  delete <guid>                        Delete an article by GUID.
  
                                       Examples:
                                         fargo article delete 11111111-1111-1111-1111-111111111111
  delete-by-external-id <external-id>  Delete an article addressed by its external id.
  
                                       Examples:
                                         fargo article delete-by-external-id 1234567890128
  update <guid>                        Update an existing article by GUID. Only the options you pass are changed.
  
                                       Measures are written as a number followed by a unit, e.g. '2.5kg' or
                                       '10cm'. Use the matching --remove-* flag to clear a value.
  
                                       Examples:
                                         fargo article update 11111111-1111-1111-1111-111111111111 --name "New name"
                                         fargo article update 11111111-1111-1111-1111-111111111111 --mass 3kg --length-x 12cm
                                         fargo article update 11111111-1111-1111-1111-111111111111 --remove-mass --remove-external-id
                                         fargo article update 11111111-1111-1111-1111-111111111111 --external-id 1234567890128
                                         fargo article update 11111111-1111-1111-1111-111111111111 --description "Steel widget"
  update-by-external-id <external-id>  Update an existing article addressed by its external id. Only the
                                       options you pass are changed.
  
                                       Measures are written as a number followed by a unit, e.g. '2.5kg'.
  
                                       Examples:
                                         fargo article update-by-external-id 1234567890128 --name "New name"
                                         fargo article update-by-external-id 1234567890128 --mass 3kg --remove-shelf-life
  set-active <guid> <active>           Activate or deactivate an article.
  
                                       An inactive article cannot get new items or new stock events, cannot be the
                                       source of a variation, pack or kit, and cannot be added to a container's
                                       allowed articles or to a supply order. Its existing items and stock stay and
                                       can still be moved and deleted.
  
                                       This is a separate operation from update and requires the ActivateArticle
                                       permission.
  
                                       Examples:
                                         fargo article set-active 11111111-1111-1111-1111-111111111111 false
                                         fargo article set-active 11111111-1111-1111-1111-111111111111 true
  set-partitions <guid>                Change the partitions of an article.
  
                                       This is a separate operation from update and requires the ChangeArticlePartitions
                                       permission. You need access to every partition you touch.
  
                                       Examples:
                                         fargo article set-partitions 11111111-1111-1111-1111-111111111111 --add 00000000-0000-0000-0000-000000000002
                                         fargo article set-partitions 11111111-1111-1111-1111-111111111111 --add 00000000-0000-0000-0000-000000000002 --remove 00000000-0000-0000-0000-000000000005
  assemble <guid>                      Assemble units of a kit or pack from its components.
  
                                       The components are taken from --from and the kit is placed in --to, both
                                       containers. An event-tracked kit records a consumed stock event per
                                       component and a produced event for the kit, and is refused when --from holds
                                       too little of a component. An entity-tracked kit creates one kit item per
                                       unit and consumes the component items into it: pass --component-item once
                                       per item (exactly the number each component needs, all directly in --from),
                                       or leave it out to take the active items that expire soonest. A consumed
                                       item lives inside its kit item, counts as no stock and cannot change until
                                       the kit is disassembled.
  
                                       --produced-at and --partition apply to the new kit items of an entity-tracked
                                       kit. With --enforce-max-mass and --enforce-max-volume the request is refused
                                       when --to would exceed its maximum mass or volume. Requires the "assemble
                                       article" permission. Prints the assembly's GUID.
  
                                       Example:
                                         fargo article assemble 11111111-1111-1111-1111-111111111111 --quantity 2 --from 22222222-2222-2222-2222-222222222222 --to 33333333-3333-3333-3333-333333333333
  disassemble <guid>                   Take whole units of a kit or pack apart into its components.
  
                                       The kit is taken from --from and its components are restored in --to, both
                                       containers. An event-tracked kit records a consumed event for the kit and a
                                       produced event per component, and is refused when --from holds too few kits.
                                       For an entity-tracked kit, pass --kit-item once per kit item (exactly
                                       --quantity of them, all directly in --from), or leave it out to take the
                                       active kit items that expire soonest. A kit item assembled in Fargo gets its
                                       consumed component items back, active again; any other kit item gets new
                                       component items. The kit item is then deleted. Refused when a component
                                       article is inactive.
  
                                       With --enforce-max-mass and --enforce-max-volume the request is refused when
                                       --to would exceed its maximum mass or volume. Requires the "assemble article"
                                       permission. Prints the assembly's GUID.
  
                                       Example:
                                         fargo article disassemble 11111111-1111-1111-1111-111111111111 --quantity 1 --from 33333333-3333-3333-3333-333333333333 --to 22222222-2222-2222-2222-222222222222
  events                               List article events as a table.
  
                                       Article events are the history of what happened to articles: created,
                                       edited, activated, deactivated, or partitions changed. An edit lists the
                                       names of the fields that changed, never their values. The events belong to
                                       their article and are deleted with it, so there is no deletion event.
                                       Results can be filtered by article, event type, actor, and time period.
                                       Requires the "read article events" permission; only events of articles you
                                       can access are returned.
  
                                       By default the list is paged interactively: a page of entries is shown
                                       and you can press 'n' for the next page, 'p' for the previous page, or
                                       'q' to quit (press Enter after the key). Passing --page or --limit
                                       switches to a single, non-interactive fetch of exactly that page.
  
                                       Examples:
                                         fargo article events
                                         fargo article events --article 11111111-1111-1111-1111-111111111111
                                         fargo article events --type 2 --actor 22222222-2222-2222-2222-222222222222
                                         fargo article events --sort -occurredat --limit 20

```

## `fargo article list`

```text
Description:
  List articles as a table.
  
  By default the list is paged interactively: a page of articles is
  shown and you can press 'n' for the next page, 'p' for the previous
  page, or 'q' to quit (press Enter after the key). Passing --page or
  --limit switches to a single, non-interactive fetch of exactly that
  page.
  
  Examples:
    fargo article list
    fargo article list --page 2
    fargo article list --page 1 --limit 50
    fargo article list --partitions 00000000-0000-0000-0000-000000000001
    fargo article list --external-id 1234567890128

Usage:
  fargo article list [options]

Options:
  --page <page>                Page number to retrieve (starts at 1). Disables interactive paging.
  --limit <limit>              Maximum number of articles per page. Disables interactive paging.
  --partitions <partitions>    Only show articles under these partition GUIDs (space-separated).
  --sort <sort>                Sort field, optionally prefixed with '-' for descending (e.g. name, -name). Fields: guid, name, description, type, trackingmode.
  --search <search>            Case-insensitive text to match against the article name or description.
  --external-id <external-id>  Only show the article with this external id (exact match, e.g. a barcode).
  --username <username>        Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>        Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help               Show help and usage information
  --api-server <api-server>    The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose                Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo article tree`

```text
Description:
  Show articles as a tree: each variation and pack nested under the
  article it derives from.
  
  Each line is tagged with its type ([article], with a variation / pack
  / kit / container hint). Kits are not nested and always appear at the
  root level. Variations and packs whose source article is not visible
  also appear at the root level.
  
  Examples:
    fargo article tree

Usage:
  fargo article tree [options]

Options:
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo article get`

```text
Description:
  Show the full details of a single article.
  
  Examples:
    fargo article get 11111111-1111-1111-1111-111111111111

Usage:
  fargo article get <guid> [options]

Arguments:
  <guid>  The article GUID.

Options:
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo article get-by-external-id`

```text
Description:
  Look up a single article by its external id.
  
  The external id is the identifier another system uses for the article, such as a barcode.
  
  Examples:
    fargo article get-by-external-id 1234567890128

Usage:
  fargo article get-by-external-id <external-id> [options]

Arguments:
  <external-id>  The external id of the article (e.g. 1234567890128).

Options:
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo article inventory`

```text
Description:
  Show the inventory of an article: the active stock, the lost stock, and the
  mass and volume of each.
  
  Lost counts lost items, lost event-tracked stock, and everything inside a lost
  container below the container you ask about. The container you ask about is
  never considered lost, so a lost container shows its own contents as active.
  The mass and volume are the stock times the article's mass and volume, and are
  left out when the article has none.
  
  Pass --at to reconstruct the figures as they were at a specific instant,
  using the item containment history, instead of the current ones.
  
  Examples:
    fargo article inventory 11111111-1111-1111-1111-111111111111
    fargo article inventory 11111111-1111-1111-1111-111111111111 --include-descendants false
    fargo article inventory 11111111-1111-1111-1111-111111111111 --at 2026-03-01T12:00:00Z

Usage:
  fargo article inventory <guid> [options]

Arguments:
  <guid>  The article GUID.

Options:
  --containers <containers>  Limit inventory to these container item GUIDs (space-separated).
  --include-descendants      Include items in nested containers. Defaults to true.
  --at <at>                  Instant (ISO 8601, e.g. 2026-03-01T12:00:00Z) at which to evaluate the inventory. Defaults to now.
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo article create`

```text
Description:
  Create a new article.
  
  The article type is inferred from the options you pass; you do not set
  it explicitly:
    - variation : --variation-from <guid>
    - pack      : --pack-from <guid> and/or --pack-quantity <n>
    - kit       : one or more --kit-component
    - container : --is-container
    - default   : none of the above
  These are mutually exclusive: combining options that imply different
  types (for example --variation-from with --pack-from) is an error.
  
  Measures are written as a number followed by a unit, e.g. '2.5kg' or
  '10cm'. Units are standard abbreviations (mass: g, kg, mg, lb, oz;
  length: mm, cm, m, in, ft). Kit components are written as
  '<article-guid>' or '<article-guid>:<quantity>' and may be repeated.
  Container allowed articles are written as
  '<article-guid>' or '<article-guid>:<max-quantity>' and may be
  repeated; when any are given, only those articles may be placed in
  the container. A max quantity is optional and only valid for an
  entity-tracked article.
  
  Examples:
    fargo article create --name "Widget"
    fargo article create --name "Widget" --mass 2.5kg --length-x 10cm --length-y 5cm --length-z 2cm
    fargo article create --name "Bundle" \
      --kit-component 11111111-1111-1111-1111-111111111111:2 \
      --kit-component 22222222-2222-2222-2222-222222222222
    fargo article create --name "Case" --is-container --container-max-mass 25kg
    fargo article create --name "Crate" --is-container \
      --allowed-article 11111111-1111-1111-1111-111111111111:10 \
      --allowed-article 22222222-2222-2222-2222-222222222222:5
    fargo article create --name "6-pack" \
      --pack-from 11111111-1111-1111-1111-111111111111 --pack-quantity 6
    fargo article create --name "Blue Widget" \
      --variation-from 11111111-1111-1111-1111-111111111111
    fargo article create --name "Widget" --unit-value-score 7
    fargo article create --name "Widget" --external-id 1234567890128
    fargo article create --name "Bulk sand" --tracking-mode event

Usage:
  fargo article create [options]

Options:
  --name <name> (REQUIRED)                       Name of the article.
  --description <description>                    Optional description of the article.
  --shelf-life <shelf-life>                      Optional shelf life (e.g. an ISO-8601 duration like 'P30D').
  --unit-value-score <unit-value-score>          Optional relative value of one unit, from 1 to 10. It is abstract (money or any criterion you choose), not a priority.
  --color <color>                                Optional color of the article (e.g. a hex code like '#FF0000').
  --mass <mass>                                  Optional mass as value+unit, e.g. '2.5kg'. Units: mg, g, kg, t, oz, lb (any case).
  --length-x <length-x>                          Optional dimension along X as value+unit, e.g. '10cm'. Units: mm, cm, m, in, ft (any case).
  --length-y <length-y>                          Optional dimension along Y as value+unit, e.g. '5cm'. Units: mm, cm, m, in, ft (any case).
  --length-z <length-z>                          Optional dimension along Z as value+unit, e.g. '2cm'. Units: mm, cm, m, in, ft (any case).
  --variation-from <variation-from>              GUID of the source article this variation is created from. Implies the article is a variation.
  --pack-from <pack-from>                        GUID of the source article this pack is composed of. Implies the article is a pack.
  --pack-quantity <pack-quantity>                Quantity of the source article contained in the pack. Implies the article is a pack.
  --is-container                                 Create the article as a container.
  --container-max-mass <container-max-mass>      Maximum mass the container can hold, as value+unit, e.g. '25kg'. Units: mg, g, kg, t, oz, lb (any case). Implies the article is a container.
  --container-max-volume <container-max-volume>  Maximum volume the container can use, as value+unit, e.g. '2m3'. Units: mm3, cm3, m3, in3, ft3 (any case). It is compared with the sum of the volumes (its three dimensions multiplied) of what is directly inside. Implies the article is a container.
  --allowed-article <allowed-article>            Article allowed inside the container as '<article-guid>' or '<article-guid>:<max-quantity>'. Repeat the option for multiple allowed articles. When one or more are given, only those articles may be inserted into the container. The maximum quantity is optional and may only be set for an entity-tracked article. Implies the article is a container.
  --external-id <external-id>                    Optional identifier of the article in another system, such as a barcode. Must be unique among articles.
  --tracking-mode <tracking-mode>                How the article's stock is tracked: 'entity' (each unit is an individual item; the default) or 'event' (aggregate quantities recorded as movement events). Container articles are always entity-tracked. A variation, pack or kit takes its source article's mode, so leave this unset for those types.
  --kit-component <kit-component>                Kit component as '<article-guid>' or '<article-guid>:<quantity>'. Repeat the option for multiple components. Implies the article is a kit.
  --partitions <partitions>                      Partition GUIDs to associate the article with (space-separated).
  --username <username>                          Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>                          Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help                                 Show help and usage information
  --api-server <api-server>                      The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose                                  Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo article update`

```text
Description:
  Update an existing article by GUID. Only the options you pass are changed.
  
  Measures are written as a number followed by a unit, e.g. '2.5kg' or
  '10cm'. Use the matching --remove-* flag to clear a value.
  
  Examples:
    fargo article update 11111111-1111-1111-1111-111111111111 --name "New name"
    fargo article update 11111111-1111-1111-1111-111111111111 --mass 3kg --length-x 12cm
    fargo article update 11111111-1111-1111-1111-111111111111 --remove-mass --remove-external-id
    fargo article update 11111111-1111-1111-1111-111111111111 --external-id 1234567890128
    fargo article update 11111111-1111-1111-1111-111111111111 --description "Steel widget"

Usage:
  fargo article update <guid> [options]

Arguments:
  <guid>  The article GUID.

Options:
  --name <name>                          New name for the article.
  --description <description>            New description. Leaves the existing value unchanged when omitted.
  --shelf-life <shelf-life>              New shelf life (e.g. 'P30D'). Leaves the existing value unchanged when omitted.
  --remove-shelf-life                    Clear the existing shelf life. Takes precedence over --shelf-life.
  --unit-value-score <unit-value-score>  New relative value of one unit, from 1 to 10. Leaves the existing value unchanged when omitted.
  --remove-unit-value-score              Clear the existing unit value score. Takes precedence over --unit-value-score.
  --mass <mass>                          New mass as value+unit, e.g. '2.5kg'. Units: mg, g, kg, t, oz, lb (any case). Leaves the existing value unchanged when omitted.
  --remove-mass                          Clear the existing mass. Takes precedence over --mass.
  --length-x <length-x>                  New dimension along X as value+unit, e.g. '10cm'. Units: mm, cm, m, in, ft (any case).
  --length-y <length-y>                  New dimension along Y as value+unit, e.g. '5cm'. Units: mm, cm, m, in, ft (any case).
  --length-z <length-z>                  New dimension along Z as value+unit, e.g. '2cm'. Units: mm, cm, m, in, ft (any case).
  --remove-length-x                      Clear the existing X dimension. Takes precedence over --length-x.
  --remove-length-y                      Clear the existing Y dimension. Takes precedence over --length-y.
  --remove-length-z                      Clear the existing Z dimension. Takes precedence over --length-z.
  --external-id <external-id>            New external id. Leaves the existing external id unchanged when omitted.
  --remove-external-id                   Clear the existing external id. Takes precedence over --external-id.
  --username <username>                  Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>                  Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help                         Show help and usage information
  --api-server <api-server>              The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose                          Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo article update-by-external-id`

```text
Description:
  Update an existing article addressed by its external id. Only the
  options you pass are changed.
  
  Measures are written as a number followed by a unit, e.g. '2.5kg'.
  
  Examples:
    fargo article update-by-external-id 1234567890128 --name "New name"
    fargo article update-by-external-id 1234567890128 --mass 3kg --remove-shelf-life

Usage:
  fargo article update-by-external-id <external-id> [options]

Arguments:
  <external-id>  The external id of the article (e.g. 1234567890128).

Options:
  --name <name>                          New name for the article.
  --description <description>            New description. Leaves the existing value unchanged when omitted.
  --shelf-life <shelf-life>              New shelf life (e.g. 'P30D'). Leaves the existing value unchanged when omitted.
  --remove-shelf-life                    Clear the existing shelf life. Takes precedence over --shelf-life.
  --unit-value-score <unit-value-score>  New relative value of one unit, from 1 to 10. Leaves the existing value unchanged when omitted.
  --remove-unit-value-score              Clear the existing unit value score. Takes precedence over --unit-value-score.
  --mass <mass>                          New mass as value+unit, e.g. '2.5kg'. Units: mg, g, kg, t, oz, lb (any case). Leaves the existing value unchanged when omitted.
  --remove-mass                          Clear the existing mass. Takes precedence over --mass.
  --length-x <length-x>                  New dimension along X as value+unit, e.g. '10cm'. Units: mm, cm, m, in, ft (any case).
  --length-y <length-y>                  New dimension along Y as value+unit, e.g. '5cm'. Units: mm, cm, m, in, ft (any case).
  --length-z <length-z>                  New dimension along Z as value+unit, e.g. '2cm'. Units: mm, cm, m, in, ft (any case).
  --remove-length-x                      Clear the existing X dimension. Takes precedence over --length-x.
  --remove-length-y                      Clear the existing Y dimension. Takes precedence over --length-y.
  --remove-length-z                      Clear the existing Z dimension. Takes precedence over --length-z.
  --external-id <external-id>            New external id. Leaves the existing external id unchanged when omitted.
  --remove-external-id                   Clear the existing external id. Takes precedence over --external-id.
  --username <username>                  Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>                  Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help                         Show help and usage information
  --api-server <api-server>              The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose                          Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo article set-active`

```text
Description:
  Activate or deactivate an article.
  
  An inactive article cannot get new items or new stock events, cannot be the
  source of a variation, pack or kit, and cannot be added to a container's
  allowed articles or to a supply order. Its existing items and stock stay and
  can still be moved and deleted.
  
  This is a separate operation from update and requires the ActivateArticle
  permission.
  
  Examples:
    fargo article set-active 11111111-1111-1111-1111-111111111111 false
    fargo article set-active 11111111-1111-1111-1111-111111111111 true

Usage:
  fargo article set-active <guid> [<active>] [options]

Arguments:
  <guid>    The article GUID.
  <active>  true to activate, false to deactivate.

Options:
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo article set-partitions`

```text
Description:
  Change the partitions of an article.
  
  This is a separate operation from update and requires the ChangeArticlePartitions
  permission. You need access to every partition you touch.
  
  Examples:
    fargo article set-partitions 11111111-1111-1111-1111-111111111111 --add 00000000-0000-0000-0000-000000000002
    fargo article set-partitions 11111111-1111-1111-1111-111111111111 --add 00000000-0000-0000-0000-000000000002 --remove 00000000-0000-0000-0000-000000000005

Usage:
  fargo article set-partitions <guid> [options]

Arguments:
  <guid>  The an article GUID.

Options:
  --add <add>                Partition GUIDs to add (space-separated).
  --remove <remove>          Partition GUIDs to remove (space-separated).
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo article assemble`

```text
Description:
  Assemble units of a kit or pack from its components.
  
  The components are taken from --from and the kit is placed in --to, both
  containers. An event-tracked kit records a consumed stock event per
  component and a produced event for the kit, and is refused when --from holds
  too little of a component. An entity-tracked kit creates one kit item per
  unit and consumes the component items into it: pass --component-item once
  per item (exactly the number each component needs, all directly in --from),
  or leave it out to take the active items that expire soonest. A consumed
  item lives inside its kit item, counts as no stock and cannot change until
  the kit is disassembled.
  
  --produced-at and --partition apply to the new kit items of an entity-tracked
  kit. With --enforce-max-mass and --enforce-max-volume the request is refused
  when --to would exceed its maximum mass or volume. Requires the "assemble
  article" permission. Prints the assembly's GUID.
  
  Example:
    fargo article assemble 11111111-1111-1111-1111-111111111111 --quantity 2 --from 22222222-2222-2222-2222-222222222222 --to 33333333-3333-3333-3333-333333333333

Usage:
  fargo article assemble <guid> [options]

Arguments:
  <guid>  The kit or pack article GUID.

Options:
  --quantity <quantity> (REQUIRED)     Units to build. A whole number for an entity-tracked kit.
  --from <from> (REQUIRED)             GUID of the container the components are taken from.
  --to <to> (REQUIRED)                 GUID of the container the kit is placed in.
  --component-item <component-item>    Entity-tracked kits only: a component item to consume. Repeat the option for each item. Omit it to take the items that expire soonest.
  --produced-at <produced-at>          Entity-tracked kits only: when the kit items were produced (ISO 8601 UTC). Their expiry is this instant plus the shelf life of the kit article.
  --partition <partition>              Entity-tracked kits only: a partition GUID for the kit items. Repeat the option for each partition.
  --enforce-max-mass                   Reject the request when the destination container would exceed its maximum mass. Off by default: without it the container can end up over its maximum.
  --enforce-max-volume                 Reject the request when the destination container would exceed its maximum volume, the volumes of what is directly inside it. Off by default: without it the container can end up over its maximum.
  --idempotency-key <idempotency-key>  A GUID that makes the request safe to retry: sending the same key again returns the first result instead of repeating it. Use a new key for a different request. A new key is generated when omitted.
  --username <username>                Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>                Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help                       Show help and usage information
  --api-server <api-server>            The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose                        Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo article disassemble`

```text
Description:
  Take whole units of a kit or pack apart into its components.
  
  The kit is taken from --from and its components are restored in --to, both
  containers. An event-tracked kit records a consumed event for the kit and a
  produced event per component, and is refused when --from holds too few kits.
  For an entity-tracked kit, pass --kit-item once per kit item (exactly
  --quantity of them, all directly in --from), or leave it out to take the
  active kit items that expire soonest. A kit item assembled in Fargo gets its
  consumed component items back, active again; any other kit item gets new
  component items. The kit item is then deleted. Refused when a component
  article is inactive.
  
  With --enforce-max-mass and --enforce-max-volume the request is refused when
  --to would exceed its maximum mass or volume. Requires the "assemble article"
  permission. Prints the assembly's GUID.
  
  Example:
    fargo article disassemble 11111111-1111-1111-1111-111111111111 --quantity 1 --from 33333333-3333-3333-3333-333333333333 --to 22222222-2222-2222-2222-222222222222

Usage:
  fargo article disassemble <guid> [options]

Arguments:
  <guid>  The kit or pack article GUID.

Options:
  --quantity <quantity> (REQUIRED)     Units to take apart. A whole number for an entity-tracked kit.
  --from <from> (REQUIRED)             GUID of the container the kit is taken from.
  --to <to> (REQUIRED)                 GUID of the container the components are restored in.
  --kit-item <kit-item>                Entity-tracked kits only: a kit item to take apart. Repeat the option for each item. Omit it to take the items that expire soonest.
  --enforce-max-mass                   Reject the request when the destination container would exceed its maximum mass. Off by default: without it the container can end up over its maximum.
  --enforce-max-volume                 Reject the request when the destination container would exceed its maximum volume, the volumes of what is directly inside it. Off by default: without it the container can end up over its maximum.
  --idempotency-key <idempotency-key>  A GUID that makes the request safe to retry: sending the same key again returns the first result instead of repeating it. Use a new key for a different request. A new key is generated when omitted.
  --username <username>                Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>                Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help                       Show help and usage information
  --api-server <api-server>            The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose                        Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo article events`

```text
Description:
  List article events as a table.
  
  Article events are the history of what happened to articles: created,
  edited, activated, deactivated, or partitions changed. An edit lists the
  names of the fields that changed, never their values. The events belong to
  their article and are deleted with it, so there is no deletion event.
  Results can be filtered by article, event type, actor, and time period.
  Requires the "read article events" permission; only events of articles you
  can access are returned.
  
  By default the list is paged interactively: a page of entries is shown
  and you can press 'n' for the next page, 'p' for the previous page, or
  'q' to quit (press Enter after the key). Passing --page or --limit
  switches to a single, non-interactive fetch of exactly that page.
  
  Examples:
    fargo article events
    fargo article events --article 11111111-1111-1111-1111-111111111111
    fargo article events --type 2 --actor 22222222-2222-2222-2222-222222222222
    fargo article events --sort -occurredat --limit 20

Usage:
  fargo article events [options]

Options:
  --article <article>        Only show events of this article GUID.
  --type <type>              Only show events of this type id (see 'fargo metadata article-event-types').
  --actor <actor>            Only show events caused by this actor GUID. Events keep the actor GUID after the actor is deleted.
  --from <from>              Only show events at or after this instant (ISO 8601 UTC).
  --to <to>                  Only show events at or before this instant (ISO 8601 UTC).
  --page <page>              Page number to retrieve (starts at 1). Disables interactive paging.
  --limit <limit>            Maximum number of events per page. Disables interactive paging.
  --sort <sort>              Sort field, optionally prefixed with '-' for descending (e.g. -occurredat). Fields: occurredat, articleeventtype, articleguid. Default: occurredat.
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo article delete`

```text
Description:
  Delete an article by GUID.
  
  Examples:
    fargo article delete 11111111-1111-1111-1111-111111111111

Usage:
  fargo article delete <guid> [options]

Arguments:
  <guid>  The article GUID.

Options:
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo article delete-by-external-id`

```text
Description:
  Delete an article addressed by its external id.
  
  Examples:
    fargo article delete-by-external-id 1234567890128

Usage:
  fargo article delete-by-external-id <external-id> [options]

Arguments:
  <external-id>  The external id of the article (e.g. 1234567890128).

Options:
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

