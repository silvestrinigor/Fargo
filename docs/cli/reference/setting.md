# Setting

Command reference for `fargo setting`, generated from the CLI's help output.

## `fargo setting`

```text
Description:
  View and change system retention and integration-event publication settings.

Usage:
  fargo setting [command] [options]

Options:
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

Commands:
  list                                List the retention settings that are set, as a table.
  
                                      A key with no entry is off: the data is kept forever. stock-event-retention
                                      applies to the stock events of event-tracked articles; audit-log-retention
                                      to audit logs. Other kinds of event are removed only when their entity is
                                      deleted. Requires the "read system" permission.
  
                                      Examples:
                                        fargo setting list
                                        fargo setting list --key stock-event-retention
  set <key>                           Set or turn off a retention setting.
  
                                      stock-event-retention says how long the stock events of event-tracked
                                      articles are kept before they are compacted into opening balances.
                                      audit-log-retention says how long audit logs are kept. Values are between 1
                                      and 36500 days. Other kinds of event are not kept on a schedule; they are
                                      removed only when their entity is deleted. The maintenance service applies
                                      the settings about once an hour.
  
                                      Compacting keeps the stock but loses who moved what before the cutoff, and
                                      the stock at an earlier instant can no longer be asked for.
  
                                      When data older than the new value exists, the next run deletes (or
                                      compacts) it, so the server refuses the change unless --acknowledge-data-loss
                                      is given. Requires the "edit system" permission; the change is audited.
  
                                      Examples:
                                        fargo setting set stock-event-retention --days 365
                                        fargo setting set audit-log-retention --days 730 --acknowledge-data-loss
                                        fargo setting set stock-event-retention --off
  list-event-publication              List every integration event type and whether new events are published.
  set-event-publication <event-type>  Enable or disable outbox publication for one exact integration event type.
```

## `fargo setting list`

```text
Description:
  List the retention settings that are set, as a table.
  
  A key with no entry is off: the data is kept forever. stock-event-retention
  applies to the stock events of event-tracked articles; audit-log-retention
  to audit logs. Other kinds of event are removed only when their entity is
  deleted. Requires the "read system" permission.
  
  Examples:
    fargo setting list
    fargo setting list --key stock-event-retention

Usage:
  fargo setting list [options]

Options:
  --key <key>                Only show this key: stock-event-retention or audit-log-retention (or its number).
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
  
  stock-event-retention says how long the stock events of event-tracked
  articles are kept before they are compacted into opening balances.
  audit-log-retention says how long audit logs are kept. Values are between 1
  and 36500 days. Other kinds of event are not kept on a schedule; they are
  removed only when their entity is deleted. The maintenance service applies
  the settings about once an hour.
  
  Compacting keeps the stock but loses who moved what before the cutoff, and
  the stock at an earlier instant can no longer be asked for.
  
  When data older than the new value exists, the next run deletes (or
  compacts) it, so the server refuses the change unless --acknowledge-data-loss
  is given. Requires the "edit system" permission; the change is audited.
  
  Examples:
    fargo setting set stock-event-retention --days 365
    fargo setting set audit-log-retention --days 730 --acknowledge-data-loss
    fargo setting set stock-event-retention --off

Usage:
  fargo setting set <key> [options]

Arguments:
  <key>  stock-event-retention or audit-log-retention (or its number, see 'fargo metadata setting-keys').

Options:
  --days <days>              How many days to keep the data.
  --off                      Turn the setting off: keep the data forever.
  --acknowledge-data-loss    Confirm that the next retention run deletes or compacts the data older than the new value.
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.
```

## `fargo setting list-event-publication`

```text
Description:
  List every integration event type and whether new events are published.

Usage:
  fargo setting list-event-publication [options]

Options:
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.
```

## `fargo setting set-event-publication`

```text
Description:
  Enable or disable outbox publication for one exact integration event type.

Usage:
  fargo setting set-event-publication <event-type> [options]

Arguments:
  <event-type>  The exact routing key, for example article.created.

Options:
  --enabled                  Publish future events of this type.
  --disabled                 Do not publish future events of this type. Stored domain events are unaffected.
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.
```

