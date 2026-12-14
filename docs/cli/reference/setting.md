# Setting

Command reference for `fargo setting`, generated from the CLI's help output.

## `fargo setting`

```text
Description:
  View and change run-time settings: how long events and audit logs are kept.

Usage:
  fargo setting [command] [options]

Options:
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

Commands:
  list       List the settings that are set, as a table.
  
             A key with no entry is off: nothing is deleted. event-retention can have a
             general value (no scope) and one value per event type; the scoped value
             wins. audit-log-retention takes no scope. Requires the "read settings"
             permission.
  
             Examples:
               fargo setting list
               fargo setting list --key event-retention
  set <key>  Set or turn off a retention setting.
  
             event-retention says how long events are kept, for every kind of event or,
             with --scope, for one kind (article, user, user-group, service-account,
             partition, container: the item events). audit-log-retention says how long audit logs
             are kept. Values are between 1 and 36500 days. The maintenance service
             applies them about once an hour.
  
             Stock events of event-tracked articles are not deleted: they are compacted
             into one opening balance per container, which keeps the stock but loses
             who moved what before the cutoff. Stock at an earlier instant can no longer
             be asked for.
  
             When data older than the new value exists, the next run deletes it, so the
             server refuses the change unless --acknowledge-data-loss is given. Requires
             the "edit settings" permission; the change is audited.
  
             Examples:
               fargo setting set event-retention --days 365
               fargo setting set event-retention --scope article --days 90 --acknowledge-data-loss
               fargo setting set audit-log-retention --days 730
               fargo setting set event-retention --scope article --off

```

## `fargo setting list`

```text
Description:
  List the settings that are set, as a table.
  
  A key with no entry is off: nothing is deleted. event-retention can have a
  general value (no scope) and one value per event type; the scoped value
  wins. audit-log-retention takes no scope. Requires the "read settings"
  permission.
  
  Examples:
    fargo setting list
    fargo setting list --key event-retention

Usage:
  fargo setting list [options]

Options:
  --key <key>                Only show this key: event-retention or audit-log-retention (or its number).
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo setting set`

```text
Description:
  Set or turn off a retention setting.
  
  event-retention says how long events are kept, for every kind of event or,
  with --scope, for one kind (article, user, user-group, service-account,
  partition, container: the item events). audit-log-retention says how long audit logs
  are kept. Values are between 1 and 36500 days. The maintenance service
  applies them about once an hour.
  
  Stock events of event-tracked articles are not deleted: they are compacted
  into one opening balance per container, which keeps the stock but loses
  who moved what before the cutoff. Stock at an earlier instant can no longer
  be asked for.
  
  When data older than the new value exists, the next run deletes it, so the
  server refuses the change unless --acknowledge-data-loss is given. Requires
  the "edit settings" permission; the change is audited.
  
  Examples:
    fargo setting set event-retention --days 365
    fargo setting set event-retention --scope article --days 90 --acknowledge-data-loss
    fargo setting set audit-log-retention --days 730
    fargo setting set event-retention --scope article --off

Usage:
  fargo setting set <key> [options]

Arguments:
  <key>  event-retention or audit-log-retention (or its number, see 'fargo metadata setting-keys').

Options:
  --scope <scope>            For event-retention, the kind of event it applies to (see 'fargo metadata event-types'). Omit for every kind.
  --days <days>              How many days to keep the data.
  --off                      Turn the setting off: keep the data forever, or use the general value again for a scope.
  --acknowledge-data-loss    Confirm that the next retention run deletes the data older than the new value.
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

