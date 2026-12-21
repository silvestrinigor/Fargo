# User

Command reference for `fargo user`, generated from the CLI's help output.

## `fargo user`

```text
Description:
  Manage user accounts (list, inspect, create, update, activate or deactivate, delete).

Usage:
  fargo user [command] [options]

Options:
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

Commands:
  list                                     List users as a table.
  
                                           By default the list is paged interactively: a page of users is shown
                                           and you can press 'n' for the next page, 'p' for the previous page, or
                                           'q' to quit (press Enter after the key). Passing --page or --limit
                                           switches to a single, non-interactive fetch of exactly that page.
  
                                           Examples:
                                             fargo user list
                                             fargo user list --page 2
                                             fargo user list --page 1 --limit 50
                                             fargo user list --partitions 00000000-0000-0000-0000-000000000001
  get <guid>                               Show the full details of a single user.
  
                                           Examples:
                                             fargo user get 00000000-0000-0000-0000-000000000004
  resolved-authorization <guid>            Show a user's direct and effective permissions and partition access.
  create                                   Create a new user account.
  
                                           Examples:
                                             fargo user create --username jdoe --password 'S3cr3t!'
                                             fargo user create --username jdoe --password 'S3cr3t!' --first-name John --last-name Doe
  update <guid>                            Update an existing user. Only the options you pass are changed.
  
                                           Examples:
                                             fargo user update 00000000-0000-0000-0000-000000000004 --first-name Jane
  set-active <guid> <active>               Activate or deactivate a user.
  
                                           This is a separate operation from update and requires its own permission.
  
                                           Examples:
                                             fargo user set-active 00000000-0000-0000-0000-000000000004 true
                                             fargo user set-active 00000000-0000-0000-0000-000000000004 false
  set-permissions <guid>                   Grant, deny and clear permissions of a user.
  
                                           Permissions are numeric ActionType codes (space-separated). Granting and
                                           denying both create an explicit record (a deny overrides a permission the
                                           user inherits from a group); clearing removes the record. This is a separate
                                           operation from update and requires the ChangeUserPermissions permission. You
                                           must hold every permission you change. You cannot change your own permissions.
  
                                           Examples:
                                             fargo user set-permissions 00000000-0000-0000-0000-000000000004 --grant 4 6
                                             fargo user set-permissions 00000000-0000-0000-0000-000000000004 --grant 4 --deny 2 --remove 3
  set-groups <guid>                        Add a user to, and remove it from, user groups.
  
                                           Joining a group hands the user the permissions of that group and of its
                                           ancestors, so you must hold all of them. This is a separate operation
                                           from update and requires the ChangeUserGroupMembers permission.
  
                                           Examples:
                                             fargo user set-groups 00000000-0000-0000-0000-000000000004 --add 00000000-0000-0000-0000-000000000003
                                             fargo user set-groups 00000000-0000-0000-0000-000000000004 --remove 00000000-0000-0000-0000-000000000003
  set-partitions <guid>                    Change the partitions of a user.
  
                                           Membership is the partitions it belongs to; access is the partitions it may
                                           reach, each with a Read or ReadAndWrite access type and as a grant or an
                                           explicit deny. A deny overrides access inherited from a group. This is a
                                           separate operation from update and requires the ChangeUserPartitions
                                           permission. You need access to every partition you touch.
  
                                           Examples:
                                             fargo user set-partitions 00000000-0000-0000-0000-000000000004 --grant-write 00000000-0000-0000-0000-000000000002
                                             fargo user set-partitions 00000000-0000-0000-0000-000000000004 --grant-read 00000000-0000-0000-0000-000000000002 --deny-access 00000000-0000-0000-0000-000000000005
  reset-password <guid>                    Reset the password of a user.
  
                                           The user must choose a new password at the next sign-in. You cannot reset
                                           your own password this way; use 'identity change-password' instead.
                                           Requires the ChangeAnotherUserPassword permission.
  
                                           Examples:
                                             fargo user reset-password 00000000-0000-0000-0000-000000000004 --password 'Temp-S3cr3t!'
  set-password-expiration <guid> <period>  Set how long the passwords of a user last by default.
  
                                           The period is an ISO-8601 duration. It applies the next time the password is
                                           changed; PT0S means it must be changed immediately. Requires the
                                           ChangeAnotherUserPassword permission.
  
                                           Examples:
                                             fargo user set-password-expiration 00000000-0000-0000-0000-000000000004 P90D
  remove-password-expiration <guid>        Stop the passwords of a user from expiring by default.
  
                                           Requires the ChangeAnotherUserPassword permission.
  
                                           Examples:
                                             fargo user remove-password-expiration 00000000-0000-0000-0000-000000000004
  events                                   List user events as a table.
  
                                           User events are the history of what happened to users:
                                           created, edited, activated, deactivated, permissions changed, user groups changed, partitions changed, password reset, or password expiration changed.
                                           An edit lists the names of the fields that changed, never their values.
                                           The events belong to their user and are deleted with it, so there is no deletion event.
                                           Results can be filtered by user, event type, actor, and time period.
                                           Requires the "read user events" permission; only events of users you
                                           can access are returned.
  
                                           By default the list is paged interactively: a page of entries is shown
                                           and you can press 'n' for the next page, 'p' for the previous page, or
                                           'q' to quit (press Enter after the key). Passing --page or --limit
                                           switches to a single, non-interactive fetch of exactly that page.
  
                                           Examples:
                                             fargo user events
                                             fargo user events --user 11111111-1111-1111-1111-111111111111
                                             fargo user events --type 2 --actor 22222222-2222-2222-2222-222222222222
                                             fargo user events --sort -occurredat --limit 20
  delete <guid>                            Delete a user by GUID.
  
                                           Examples:
                                             fargo user delete 00000000-0000-0000-0000-000000000004
```

## `fargo user list`

```text
Description:
  List users as a table.
  
  By default the list is paged interactively: a page of users is shown
  and you can press 'n' for the next page, 'p' for the previous page, or
  'q' to quit (press Enter after the key). Passing --page or --limit
  switches to a single, non-interactive fetch of exactly that page.
  
  Examples:
    fargo user list
    fargo user list --page 2
    fargo user list --page 1 --limit 50
    fargo user list --partitions 00000000-0000-0000-0000-000000000001

Usage:
  fargo user list [options]

Options:
  --page <page>              Page number to retrieve (starts at 1). Disables interactive paging.
  --limit <limit>            Maximum number of users per page. Disables interactive paging.
  --partitions <partitions>  Only show users under these partition GUIDs (space-separated).
  --sort <sort>              Sort field, optionally prefixed with '-' for descending (e.g. -name). Fields: guid, nameid, firstname, lastname, isactive.
  --search <search>          Case-insensitive text to match against the user nameid.
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.
```

## `fargo user get`

```text
Description:
  Show the full details of a single user.
  
  Examples:
    fargo user get 00000000-0000-0000-0000-000000000004

Usage:
  fargo user get <guid> [options]

Arguments:
  <guid>  The user GUID.

Options:
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.
```

## `fargo user resolved-authorization`

```text
Description:
  Show a user's direct and effective permissions and partition access.

Usage:
  fargo user resolved-authorization <guid> [options]

Arguments:
  <guid>  The user GUID.

Options:
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.
```

## `fargo user create`

```text
Description:
  Create a new user account.
  
  Examples:
    fargo user create --username jdoe --password 'S3cr3t!'
    fargo user create --username jdoe --password 'S3cr3t!' --first-name John --last-name Doe

Usage:
  fargo user create [options]

Options:
  --username <username> (REQUIRED)  Username (nameid) for the new user.
  --password <password> (REQUIRED)  Initial password for the new user.
  --first-name <first-name>         First name of the user.
  --last-name <last-name>           Last name of the user.
  --active                          Whether the user is active. Defaults to true.
  --username <username>             Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>             Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help                    Show help and usage information
  --api-server <api-server>         The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose                     Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.
```

## `fargo user update`

```text
Description:
  Update an existing user. Only the options you pass are changed.
  
  Examples:
    fargo user update 00000000-0000-0000-0000-000000000004 --first-name Jane

Usage:
  fargo user update <guid> [options]

Arguments:
  <guid>  The user GUID.

Options:
  --username <username>      New username (nameid) for the user.
  --first-name <first-name>  New first name.
  --last-name <last-name>    New last name.
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.
```

## `fargo user set-active`

```text
Description:
  Activate or deactivate a user.
  
  This is a separate operation from update and requires its own permission.
  
  Examples:
    fargo user set-active 00000000-0000-0000-0000-000000000004 true
    fargo user set-active 00000000-0000-0000-0000-000000000004 false

Usage:
  fargo user set-active <guid> [<active>] [options]

Arguments:
  <guid>    The user GUID.
  <active>  true to activate, false to deactivate.

Options:
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.
```

## `fargo user set-permissions`

```text
Description:
  Grant, deny and clear permissions of a user.
  
  Permissions are numeric ActionType codes (space-separated). Granting and
  denying both create an explicit record (a deny overrides a permission the
  user inherits from a group); clearing removes the record. This is a separate
  operation from update and requires the ChangeUserPermissions permission. You
  must hold every permission you change. You cannot change your own permissions.
  
  Examples:
    fargo user set-permissions 00000000-0000-0000-0000-000000000004 --grant 4 6
    fargo user set-permissions 00000000-0000-0000-0000-000000000004 --grant 4 --deny 2 --remove 3

Usage:
  fargo user set-permissions <guid> [options]

Arguments:
  <guid>  The a user GUID.

Options:
  --grant <grant>            ActionType permission codes to grant (space-separated).
  --deny <deny>              ActionType permission codes to explicitly deny (space-separated).
  --remove <remove>          ActionType permission codes to clear (space-separated).
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.
```

## `fargo user set-groups`

```text
Description:
  Add a user to, and remove it from, user groups.
  
  Joining a group hands the user the permissions of that group and of its
  ancestors, so you must hold all of them. This is a separate operation
  from update and requires the ChangeUserGroupMembers permission.
  
  Examples:
    fargo user set-groups 00000000-0000-0000-0000-000000000004 --add 00000000-0000-0000-0000-000000000003
    fargo user set-groups 00000000-0000-0000-0000-000000000004 --remove 00000000-0000-0000-0000-000000000003

Usage:
  fargo user set-groups <guid> [options]

Arguments:
  <guid>  The user GUID.

Options:
  --add <add>                User group GUIDs to add the user to (space-separated).
  --remove <remove>          User group GUIDs to remove the user from (space-separated).
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.
```

## `fargo user set-partitions`

```text
Description:
  Change the partitions of a user.
  
  Membership is the partitions it belongs to; access is the partitions it may
  reach, each with a Read or ReadAndWrite access type and as a grant or an
  explicit deny. A deny overrides access inherited from a group. This is a
  separate operation from update and requires the ChangeUserPartitions
  permission. You need access to every partition you touch.
  
  Examples:
    fargo user set-partitions 00000000-0000-0000-0000-000000000004 --grant-write 00000000-0000-0000-0000-000000000002
    fargo user set-partitions 00000000-0000-0000-0000-000000000004 --grant-read 00000000-0000-0000-0000-000000000002 --deny-access 00000000-0000-0000-0000-000000000005

Usage:
  fargo user set-partitions <guid> [options]

Arguments:
  <guid>  The a user GUID.

Options:
  --add-memberships <add-memberships>        Partition GUIDs to add to the membership (space-separated).
  --remove-memberships <remove-memberships>  Partition GUIDs to remove from the membership (space-separated).
  --grant-read <grant-read>                  Partition GUIDs to grant read-only access to (space-separated).
  --grant-write <grant-write>                Partition GUIDs to grant read and write access to (space-separated).
  --deny-access <deny-access>                Partition GUIDs to explicitly deny access to (space-separated).
  --remove-accesses <remove-accesses>        Partition GUIDs to clear the access record of (space-separated).
  --username <username>                      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>                      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help                             Show help and usage information
  --api-server <api-server>                  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose                              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.
```

## `fargo user reset-password`

```text
Description:
  Reset the password of a user.
  
  The user must choose a new password at the next sign-in. You cannot reset
  your own password this way; use 'identity change-password' instead.
  Requires the ChangeAnotherUserPassword permission.
  
  Examples:
    fargo user reset-password 00000000-0000-0000-0000-000000000004 --password 'Temp-S3cr3t!'

Usage:
  fargo user reset-password <guid> [options]

Arguments:
  <guid>  The user GUID.

Options:
  --password <password> (REQUIRED)  The new temporary password.
  --username <username>             Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>             Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help                    Show help and usage information
  --api-server <api-server>         The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose                     Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.
```

## `fargo user set-password-expiration`

```text
Description:
  Set how long the passwords of a user last by default.
  
  The period is an ISO-8601 duration. It applies the next time the password is
  changed; PT0S means it must be changed immediately. Requires the
  ChangeAnotherUserPassword permission.
  
  Examples:
    fargo user set-password-expiration 00000000-0000-0000-0000-000000000004 P90D

Usage:
  fargo user set-password-expiration <guid> <period> [options]

Arguments:
  <guid>    The user GUID.
  <period>  The expiration period as an ISO-8601 duration, e.g. P90D.

Options:
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.
```

## `fargo user remove-password-expiration`

```text
Description:
  Stop the passwords of a user from expiring by default.
  
  Requires the ChangeAnotherUserPassword permission.
  
  Examples:
    fargo user remove-password-expiration 00000000-0000-0000-0000-000000000004

Usage:
  fargo user remove-password-expiration <guid> [options]

Arguments:
  <guid>  The user GUID.

Options:
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.
```

## `fargo user events`

```text
Description:
  List user events as a table.
  
  User events are the history of what happened to users:
  created, edited, activated, deactivated, permissions changed, user groups changed, partitions changed, password reset, or password expiration changed.
  An edit lists the names of the fields that changed, never their values.
  The events belong to their user and are deleted with it, so there is no deletion event.
  Results can be filtered by user, event type, actor, and time period.
  Requires the "read user events" permission; only events of users you
  can access are returned.
  
  By default the list is paged interactively: a page of entries is shown
  and you can press 'n' for the next page, 'p' for the previous page, or
  'q' to quit (press Enter after the key). Passing --page or --limit
  switches to a single, non-interactive fetch of exactly that page.
  
  Examples:
    fargo user events
    fargo user events --user 11111111-1111-1111-1111-111111111111
    fargo user events --type 2 --actor 22222222-2222-2222-2222-222222222222
    fargo user events --sort -occurredat --limit 20

Usage:
  fargo user events [options]

Options:
  --user <user>              Only show events of this user GUID.
  --type <type>              Only show events of this type id (see 'fargo metadata user-event-types').
  --actor <actor>            Only show events caused by this actor GUID. Events keep the actor GUID after the actor is deleted.
  --from <from>              Only show events at or after this instant (ISO 8601 UTC).
  --to <to>                  Only show events at or before this instant (ISO 8601 UTC).
  --page <page>              Page number to retrieve (starts at 1). Disables interactive paging.
  --limit <limit>            Maximum number of events per page. Disables interactive paging.
  --sort <sort>              Sort field, optionally prefixed with '-' for descending (e.g. -occurredat). Fields: occurredat, usereventtype, userguid. Default: occurredat.
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.
```

## `fargo user delete`

```text
Description:
  Delete a user by GUID.
  
  Examples:
    fargo user delete 00000000-0000-0000-0000-000000000004

Usage:
  fargo user delete <guid> [options]

Arguments:
  <guid>  The user GUID.

Options:
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.
```

