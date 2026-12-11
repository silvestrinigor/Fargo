# User Group

Command reference for `fargo user-group`, generated from the CLI's help output.

## `fargo user-group`

```text
Description:
  Manage user groups - collections of users that share permissions.

Usage:
  fargo user-group [command] [options]

Options:
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

Commands:
  list                        List user groups as a table.
  
                              By default the list is paged interactively: a page of user groups is
                              shown and you can press 'n' for the next page, 'p' for the previous
                              page, or 'q' to quit (press Enter after the key). Passing --page or
                              --limit switches to a single, non-interactive fetch of exactly that
                              page.
  
                              Examples:
                                fargo user-group list
                                fargo user-group list --page 2
                                fargo user-group list --page 1 --limit 50
                                fargo user-group list --partitions 00000000-0000-0000-0000-000000000001
  tree                        Show user groups as a tree: child groups nested under their parent,
                              and member users nested under each group.
  
                              Each line is tagged with its type ([group] or [user]). Users that
                              are not in any group appear at the root level, alongside the
                              top-level groups.
  
                              Examples:
                                fargo user-group tree
  get <guid>                  Show the full details of a single user group.
  
                              Examples:
                                fargo user-group get 00000000-0000-0000-0000-000000000003
  create                      Create a new user group, optionally nested under a parent group.
  
                              Examples:
                                fargo user-group create --name warehouse-ops
                                fargo user-group create --name warehouse-ops --parent 00000000-0000-0000-0000-000000000003
  update <guid>               Update the name or description of an existing user group. Only the options you pass are changed.
  
                              Activation, permissions, partitions and the parent group have their own
                              commands: set-active, set-permissions, set-partitions, set-parent and remove-parent.
  
                              Examples:
                                fargo user-group update 00000000-0000-0000-0000-000000000003 --name editors
                                fargo user-group update 00000000-0000-0000-0000-000000000003 --description "Content editors"
  set-active <guid> <active>  Activate or deactivate a user group.
  
                              This is a separate operation from update and requires its own permission.
  
                              Examples:
                                fargo user-group set-active 00000000-0000-0000-0000-000000000003 true
                                fargo user-group set-active 00000000-0000-0000-0000-000000000003 false
  set-permissions <guid>      Grant and revoke permissions of a user group.
  
                              Permissions are numeric ActionType codes (space-separated). This is a
                              separate operation from update and requires the ChangeUserGroupPermissions
                              permission. You must hold every permission you grant or revoke.
  
                              Examples:
                                fargo user-group set-permissions 00000000-0000-0000-0000-000000000003 --add 4 6
                                fargo user-group set-permissions 00000000-0000-0000-0000-000000000003 --add 4 --remove 2
  set-partitions <guid>       Change the partitions of a user group.
  
                              Membership is the partitions it belongs to; access is the partitions it
                              may reach. This is a separate operation from update and requires the
                              ChangeUserGroupPartitions permission. You need access to every partition you touch.
  
                              Examples:
                                fargo user-group set-partitions 00000000-0000-0000-0000-000000000003 --add-accesses 00000000-0000-0000-0000-000000000002
                                fargo user-group set-partitions 00000000-0000-0000-0000-000000000003 --add-memberships 00000000-0000-0000-0000-000000000002 --remove-accesses 00000000-0000-0000-0000-000000000005
  set-parent <guid>           Place a user group under a parent group.
  
                              Members of the group inherit the permissions of the parent and of its
                              ancestors, so you must hold all of them. This is a separate operation from
                              update and requires the ChangeUserGroupParent permission. Use 'remove-parent'
                              to detach the group.
  
                              Examples:
                                fargo user-group set-parent 00000000-0000-0000-0000-000000000003 --parent 00000000-0000-0000-0000-000000000009
  remove-parent <guid>        Detach a user group from its parent.
  
                              Members stop inheriting the permissions of the parent. Requires the
                              ChangeUserGroupParent permission.
  
                              Examples:
                                fargo user-group remove-parent 00000000-0000-0000-0000-000000000003
  events                      List user group events as a table.
  
                              User group events are the history of what happened to user groups:
                              created, edited, activated, deactivated, permissions changed, partitions changed, or parent changed.
                              An edit lists the names of the fields that changed, never their values.
                              The events belong to their group and are deleted with it, so there is no deletion event.
                              Results can be filtered by user group, event type, actor, and time period.
                              Requires the "read user group events" permission; only events of user groups you
                              can access are returned.
  
                              By default the list is paged interactively: a page of entries is shown
                              and you can press 'n' for the next page, 'p' for the previous page, or
                              'q' to quit (press Enter after the key). Passing --page or --limit
                              switches to a single, non-interactive fetch of exactly that page.
  
                              Examples:
                                fargo user-group events
                                fargo user-group events --user-group 11111111-1111-1111-1111-111111111111
                                fargo user-group events --type 2 --actor 22222222-2222-2222-2222-222222222222
                                fargo user-group events --sort -occurredat --limit 20
  delete <guid>               Delete a user group by GUID.
  
                              Examples:
                                fargo user-group delete 00000000-0000-0000-0000-000000000003

```

## `fargo user-group list`

```text
Description:
  List user groups as a table.
  
  By default the list is paged interactively: a page of user groups is
  shown and you can press 'n' for the next page, 'p' for the previous
  page, or 'q' to quit (press Enter after the key). Passing --page or
  --limit switches to a single, non-interactive fetch of exactly that
  page.
  
  Examples:
    fargo user-group list
    fargo user-group list --page 2
    fargo user-group list --page 1 --limit 50
    fargo user-group list --partitions 00000000-0000-0000-0000-000000000001

Usage:
  fargo user-group list [options]

Options:
  --page <page>              Page number to retrieve (starts at 1). Disables interactive paging.
  --limit <limit>            Maximum number of user groups per page. Disables interactive paging.
  --partitions <partitions>  Only show user groups under these partition GUIDs (space-separated).
  --sort <sort>              Sort field, optionally prefixed with '-' for descending (e.g. -name). Fields: guid, nameid, description, isactive.
  --search <search>          Case-insensitive text to match against the user group nameid or description.
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo user-group tree`

```text
Description:
  Show user groups as a tree: child groups nested under their parent,
  and member users nested under each group.
  
  Each line is tagged with its type ([group] or [user]). Users that
  are not in any group appear at the root level, alongside the
  top-level groups.
  
  Examples:
    fargo user-group tree

Usage:
  fargo user-group tree [options]

Options:
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo user-group get`

```text
Description:
  Show the full details of a single user group.
  
  Examples:
    fargo user-group get 00000000-0000-0000-0000-000000000003

Usage:
  fargo user-group get <guid> [options]

Arguments:
  <guid>  The user group GUID.

Options:
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo user-group create`

```text
Description:
  Create a new user group, optionally nested under a parent group.
  
  Examples:
    fargo user-group create --name warehouse-ops
    fargo user-group create --name warehouse-ops --parent 00000000-0000-0000-0000-000000000003

Usage:
  fargo user-group create [options]

Options:
  --name <name> (REQUIRED)   Name identifier (nameid) for the user group.
  --active                   Whether the group is active. Defaults to true.
  --parent <parent>          GUID of the parent user group.
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo user-group update`

```text
Description:
  Update the name or description of an existing user group. Only the options you pass are changed.
  
  Activation, permissions, partitions and the parent group have their own
  commands: set-active, set-permissions, set-partitions, set-parent and remove-parent.
  
  Examples:
    fargo user-group update 00000000-0000-0000-0000-000000000003 --name editors
    fargo user-group update 00000000-0000-0000-0000-000000000003 --description "Content editors"

Usage:
  fargo user-group update <guid> [options]

Arguments:
  <guid>  The user group GUID.

Options:
  --name <name>                New name identifier (nameid) for the user group.
  --description <description>  New description.
  --username <username>        Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>        Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help               Show help and usage information
  --api-server <api-server>    The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose                Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo user-group set-active`

```text
Description:
  Activate or deactivate a user group.
  
  This is a separate operation from update and requires its own permission.
  
  Examples:
    fargo user-group set-active 00000000-0000-0000-0000-000000000003 true
    fargo user-group set-active 00000000-0000-0000-0000-000000000003 false

Usage:
  fargo user-group set-active <guid> [<active>] [options]

Arguments:
  <guid>    The user group GUID.
  <active>  true to activate, false to deactivate.

Options:
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo user-group set-permissions`

```text
Description:
  Grant and revoke permissions of a user group.
  
  Permissions are numeric ActionType codes (space-separated). This is a
  separate operation from update and requires the ChangeUserGroupPermissions
  permission. You must hold every permission you grant or revoke.
  
  Examples:
    fargo user-group set-permissions 00000000-0000-0000-0000-000000000003 --add 4 6
    fargo user-group set-permissions 00000000-0000-0000-0000-000000000003 --add 4 --remove 2

Usage:
  fargo user-group set-permissions <guid> [options]

Arguments:
  <guid>  The a user group GUID.

Options:
  --add <add>                ActionType permission codes to grant (space-separated).
  --remove <remove>          ActionType permission codes to revoke (space-separated).
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo user-group set-partitions`

```text
Description:
  Change the partitions of a user group.
  
  Membership is the partitions it belongs to; access is the partitions it
  may reach. This is a separate operation from update and requires the
  ChangeUserGroupPartitions permission. You need access to every partition you touch.
  
  Examples:
    fargo user-group set-partitions 00000000-0000-0000-0000-000000000003 --add-accesses 00000000-0000-0000-0000-000000000002
    fargo user-group set-partitions 00000000-0000-0000-0000-000000000003 --add-memberships 00000000-0000-0000-0000-000000000002 --remove-accesses 00000000-0000-0000-0000-000000000005

Usage:
  fargo user-group set-partitions <guid> [options]

Arguments:
  <guid>  The a user group GUID.

Options:
  --add-memberships <add-memberships>        Partition GUIDs to add to the membership (space-separated).
  --remove-memberships <remove-memberships>  Partition GUIDs to remove from the membership (space-separated).
  --add-accesses <add-accesses>              Partition GUIDs to grant access to (space-separated).
  --remove-accesses <remove-accesses>        Partition GUIDs to revoke access from (space-separated).
  --username <username>                      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>                      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help                             Show help and usage information
  --api-server <api-server>                  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose                              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo user-group set-parent`

```text
Description:
  Place a user group under a parent group.
  
  Members of the group inherit the permissions of the parent and of its
  ancestors, so you must hold all of them. This is a separate operation from
  update and requires the ChangeUserGroupParent permission. Use 'remove-parent'
  to detach the group.
  
  Examples:
    fargo user-group set-parent 00000000-0000-0000-0000-000000000003 --parent 00000000-0000-0000-0000-000000000009

Usage:
  fargo user-group set-parent <guid> [options]

Arguments:
  <guid>  The user group GUID.

Options:
  --parent <parent> (REQUIRED)  GUID of the new parent user group.
  --username <username>         Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>         Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help                Show help and usage information
  --api-server <api-server>     The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose                 Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo user-group remove-parent`

```text
Description:
  Detach a user group from its parent.
  
  Members stop inheriting the permissions of the parent. Requires the
  ChangeUserGroupParent permission.
  
  Examples:
    fargo user-group remove-parent 00000000-0000-0000-0000-000000000003

Usage:
  fargo user-group remove-parent <guid> [options]

Arguments:
  <guid>  The user group GUID.

Options:
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo user-group events`

```text
Description:
  List user group events as a table.
  
  User group events are the history of what happened to user groups:
  created, edited, activated, deactivated, permissions changed, partitions changed, or parent changed.
  An edit lists the names of the fields that changed, never their values.
  The events belong to their group and are deleted with it, so there is no deletion event.
  Results can be filtered by user group, event type, actor, and time period.
  Requires the "read user group events" permission; only events of user groups you
  can access are returned.
  
  By default the list is paged interactively: a page of entries is shown
  and you can press 'n' for the next page, 'p' for the previous page, or
  'q' to quit (press Enter after the key). Passing --page or --limit
  switches to a single, non-interactive fetch of exactly that page.
  
  Examples:
    fargo user-group events
    fargo user-group events --user-group 11111111-1111-1111-1111-111111111111
    fargo user-group events --type 2 --actor 22222222-2222-2222-2222-222222222222
    fargo user-group events --sort -occurredat --limit 20

Usage:
  fargo user-group events [options]

Options:
  --user-group <user-group>  Only show events of this user group GUID.
  --type <type>              Only show events of this type id (see 'fargo metadata user-group-event-types').
  --actor <actor>            Only show events caused by this actor GUID. Events keep the actor GUID after the actor is deleted.
  --from <from>              Only show events at or after this instant (ISO 8601 UTC).
  --to <to>                  Only show events at or before this instant (ISO 8601 UTC).
  --page <page>              Page number to retrieve (starts at 1). Disables interactive paging.
  --limit <limit>            Maximum number of events per page. Disables interactive paging.
  --sort <sort>              Sort field, optionally prefixed with '-' for descending (e.g. -occurredat). Fields: occurredat, usergroupeventtype, usergroupguid. Default: occurredat.
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo user-group delete`

```text
Description:
  Delete a user group by GUID.
  
  Examples:
    fargo user-group delete 00000000-0000-0000-0000-000000000003

Usage:
  fargo user-group delete <guid> [options]

Arguments:
  <guid>  The user group GUID.

Options:
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

