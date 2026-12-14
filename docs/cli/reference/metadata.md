# Metadata

Command reference for `fargo metadata`, generated from the CLI's help output.

## `fargo metadata`

```text
Description:
  List the numeric codes and names the API uses for its enumerations.

Usage:
  fargo metadata [command] [options]

Options:
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

Commands:
  entity-types                 List the entity types.
  
                               Examples:
                                 fargo metadata entity-types
  audit-log-types              List the audit log types.
  
                               Examples:
                                 fargo metadata audit-log-types
  action-types                 List the action (permission) types.
  
                               Examples:
                                 fargo metadata action-types
  actor-types                  List the actor types.
  
                               Examples:
                                 fargo metadata actor-types
  article-types                List the article types.
  
                               Examples:
                                 fargo metadata article-types
  article-tracking-modes       List the article tracking modes.
  
                               Examples:
                                 fargo metadata article-tracking-modes
  article-item-event-types     List the item event types.
  
                               Examples:
                                 fargo metadata article-item-event-types
  supply-order-statuses        List the supply order statuses.
  
                               Examples:
                                 fargo metadata supply-order-statuses
  audit-source-types           List the audit source types.
  
                               Examples:
                                 fargo metadata audit-source-types
  article-event-types          List the article event types.
  
                               Examples:
                                 fargo metadata article-event-types
  user-event-types             List the user event types.
  
                               Examples:
                                 fargo metadata user-event-types
  user-group-event-types       List the user group event types.
  
                               Examples:
                                 fargo metadata user-group-event-types
  service-account-event-types  List the service account event types.
  
                               Examples:
                                 fargo metadata service-account-event-types
  partition-event-types        List the partition event types.
  
                               Examples:
                                 fargo metadata partition-event-types
  setting-keys                 List the setting keys.
  
                               Examples:
                                 fargo metadata setting-keys
  event-types                  List the event types, the scopes of an event retention.
  
                               Examples:
                                 fargo metadata event-types
  item-event-types             List the container event types.
  
                               Examples:
                                 fargo metadata item-event-types
  capacity-bands               List the capacity bands of a container.
  
                               Examples:
                                 fargo metadata capacity-bands
  error-types                  List the error types.
  
                               Examples:
                                 fargo metadata error-types

