# Server

Command reference for `fargo server`, generated from the CLI's help output.

## `fargo server`

```text
Description:
  Show what the Fargo server announces about itself.

Usage:
  fargo server [command] [options]

Options:
  --username <username>  Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>  Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help         Show help and usage information
  --server <server>      The Fargo server URL to connect to (e.g. https://localhost:7563). Overrides the configured server for this invocation.
  -v, --verbose          Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

Commands:
  info  Show the services the server announces: the API and the real-time service.
  
        The server answers without a login. The real-time status is the one the API saw last,
        up to 30 seconds ago. With --messaging, also show the names an integrator needs to
        exchange messages with the server (needs a login).
  
        Examples:
          fargo server info
          fargo server info --json
          fargo server info --messaging
          fargo --server https://fargo.example.com server info

```

## `fargo server info`

```text
Description:
  Show the services the server announces: the API and the real-time service.
  
  The server answers without a login. The real-time status is the one the API saw last,
  up to 30 seconds ago. With --messaging, also show the names an integrator needs to
  exchange messages with the server (needs a login).
  
  Examples:
    fargo server info
    fargo server info --json
    fargo server info --messaging
    fargo --server https://fargo.example.com server info

Usage:
  fargo server info [options]

Options:
  --json                 Write the documents as JSON.
  --messaging            Also show the messaging names (integration events and inbox). Requires a login.
  --username <username>  Username to authenticate with for this invocation. Provide together with --password to sign in just for this command.
  --password <password>  Password to authenticate with for this invocation. Provide together with --username to sign in just for this command.
  -?, -h, --help         Show help and usage information
  --server <server>      The Fargo server URL to connect to (e.g. https://localhost:7563). Overrides the configured server for this invocation.
  -v, --verbose          Show detailed diagnostics for errors, including exception types, inner exceptions, and stack traces.

```

