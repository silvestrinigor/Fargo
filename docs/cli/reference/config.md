# Config

Command reference for `fargo config`, generated from the CLI's help output.

## `fargo config`

```text
Description:
  Manage CLI configuration (the API URL this CLI connects to, and the real-time service URL).

Usage:
  fargo config [command] [options]

Options:
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

Commands:
  set-api-server         Set and persist the URL of the Fargo API the CLI connects to by default.
  
                         This is used when a command does not pass --api-server explicitly.
  
                         Examples:
                           fargo config set-api-server --url https://localhost:7563
  get-api-server         Print the configured default Fargo API URL.
  
                         Examples:
                           fargo config get-api-server
  set-realtime-server    Set and persist the Fargo real-time service URL used by 'fargo realtime watch'.
  
                         It is used when 'fargo realtime watch' does not pass --realtime-server.
  
                         Examples:
                           fargo config set-realtime-server --url https://localhost:7571
  get-realtime-server    Print the configured Fargo real-time service URL.
  
                         Examples:
                           fargo config get-realtime-server
  clear-realtime-server  Remove the configured real-time service URL.
  
                         Without a configured URL, 'fargo realtime watch' needs --realtime-server.
  
                         Examples:
                           fargo config clear-realtime-server
  show                   Show the current CLI configuration.
  
                         Examples:
                           fargo config show

```

## `fargo config set-api-server`

```text
Description:
  Set and persist the URL of the Fargo API the CLI connects to by default.
  
  This is used when a command does not pass --api-server explicitly.
  
  Examples:
    fargo config set-api-server --url https://localhost:7563

Usage:
  fargo config set-api-server [options]

Options:
  --url <url> (REQUIRED)     The Fargo API URL (e.g. https://localhost:7563).
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo config get-api-server`

```text
Description:
  Print the configured default Fargo API URL.
  
  Examples:
    fargo config get-api-server

Usage:
  fargo config get-api-server [options]

Options:
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo config set-realtime-server`

```text
Description:
  Set and persist the Fargo real-time service URL used by 'fargo realtime watch'.
  
  It is used when 'fargo realtime watch' does not pass --realtime-server.
  
  Examples:
    fargo config set-realtime-server --url https://localhost:7571

Usage:
  fargo config set-realtime-server [options]

Options:
  --url <url> (REQUIRED)     The real-time service URL (e.g. https://localhost:7571).
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo config get-realtime-server`

```text
Description:
  Print the configured Fargo real-time service URL.
  
  Examples:
    fargo config get-realtime-server

Usage:
  fargo config get-realtime-server [options]

Options:
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo config clear-realtime-server`

```text
Description:
  Remove the configured real-time service URL.
  
  Without a configured URL, 'fargo realtime watch' needs --realtime-server.
  
  Examples:
    fargo config clear-realtime-server

Usage:
  fargo config clear-realtime-server [options]

Options:
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

## `fargo config show`

```text
Description:
  Show the current CLI configuration.
  
  Examples:
    fargo config show

Usage:
  fargo config show [options]

Options:
  --username <username>      Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>      Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help             Show help and usage information
  --api-server <api-server>  The Fargo API URL to connect to (e.g. https://localhost:7563). Overrides the configured API server for this invocation.
  -v, --verbose              Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

