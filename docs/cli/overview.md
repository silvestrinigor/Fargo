# CLI Overview

`fargo` is the command-line client for the Fargo inventory API. It wraps the
[Web API](~/web-api/overview.md) with a convenient terminal interface,
stores your session token, and targets a configurable server.

For the full, generated list of commands and options, see the
[Command Reference](reference/index.md).

## Running the CLI

Install the `fargo` executable with the installer described in
[Getting Started](getting-started.md#1-install-the-cli), then run:

```bash
fargo <command> [options]
```

From a checkout, you can run the `Fargo.Cli` project instead:

```bash
dotnet run --project src/Fargo.Cli -- <command> [options]
```

The examples throughout these docs use `fargo`.

Run any command with `--help` to see its description, options, and examples:

```bash
fargo --help
fargo article --help
fargo article create --help
```

## Command groups

| Group | Description |
| --- | --- |
| `config` | Manage CLI configuration (the server URLs the CLI connects to). |
| `identity` | Authenticate: login, logout, change password. |
| `articles` | Manage articles — the catalog of product definitions. |
| `items` | Manage items — physical instances of articles and their locations. |
| `partitions` | Manage partitions — the hierarchy used to scope and group data. |
| `user-groups` | Manage user groups — collections of users that share permissions. |
| `users` | Manage user accounts. |
| `audit` | View audit logs — a record of actions performed in the system. |
| `realtime` | Watch changes pushed live by the real-time service (see below). |
| `server` | Show what the server announces: its services and, for integrators, its messaging names. |

## Global options

| Option | Scope | Description |
| --- | --- | --- |
| `--server <url>` | Every command | Override the configured server for this one invocation. |
| `--username <name>` | Resource commands | Authenticate ad hoc for this one invocation (with `--password`). Not available on `identity` commands. |
| `--password <value>` | Resource commands | Paired with `--username`. Not available on `identity` commands. |

`--username`/`--password` let you run a single command as a given user without
changing your stored session. They are intentionally unavailable on the
`identity` commands, which manage authentication themselves.

## Authentication and sessions

- Authenticate once with `fargo identity login`; the access and refresh tokens
  are stored in your operating system's credential store: the Windows
  Credential Manager, the macOS keychain, or the Secret Service on Linux.
- **On Linux, the Secret Service needs `libsecret` and a keyring daemon.**
  Without them, commands that need a session stop with a message saying so;
  `fargo config` commands still work. On Debian or Ubuntu, install them with
  `sudo apt install libsecret-1-0 gnome-keyring`. On a headless machine,
  pass `--username` and `--password` to sign in for a single command instead.
- **Tokens are bound to the server they were issued for.** A token obtained
  against one server is never sent to another, so switching `--server` or the
  configured server will not reuse the wrong token.
- **Expired access tokens are refreshed automatically.** Before a command runs,
  if the stored access token has expired, the CLI refreshes it using the stored
  refresh token. If the refresh token is also expired, the command reports an
  authentication error and you log in again.
- `fargo identity login` can prompt for the password securely when `--password`
  is omitted, so the secret never appears in your shell history.

## Output

Human-friendly, plain-text output:

- **List** commands render an aligned ASCII table with a header and a result
  count, or a friendly "No results." message when empty.
- **Get** commands render an aligned key/value detail block.
- **Create / update / delete** commands print a concise confirmation.
- **Enumerations are shown by name**, not by number — for example an audit log
  type is shown as `entity-created` rather than `1`.

## Errors

API errors are rendered as concise messages instead of stack traces:

- `401 Unauthorized` — you are not authenticated or your session expired. Run
  `fargo identity login`, or provide `--username`/`--password`.
- `403 Forbidden` — you are authenticated but lack permission for the action.

When the server returns problem details, the message includes the server's
explanation and a trace id for support.

## Watching live changes

`fargo realtime watch` connects to the [real-time service](../server/realtime.md)
and prints a block per change, until Ctrl+C:

```text
$ fargo realtime watch
Watching https://localhost:7571/hubs/fargo. Press Ctrl+C to stop.
2026-11-06 14:03:40Z  article.edited  Screw M6
                      entity     article
                      guid       a3e9d1c2-0000-4000-8000-000000000002
                      change     edited
                      by         0a1b2c3d-0000-4000-8000-000000000003
                      changed    name, description

2026-11-06 14:04:05Z  item.moved  Screw M6
                      entity     item
                      guid       8e2e2681-37a4-43dc-a77d-20d2b153c2ce
                      change     edited
                      by         0a1b2c3d-0000-4000-8000-000000000003
                      article    5b1f0e7a-0000-4000-8000-000000000010
                      from       8c2d4f11-0000-4000-8000-000000000011
                      to         9d3e5a22-0000-4000-8000-000000000012
```

- **What you see:** only changes to entities in partitions you can access:
  articles (including stock changes), items, users, user groups, service
  accounts and partitions.
- **Fields:** everything shown comes from the real-time service. The header is
  the time, the event type (such as `item.moved` or
  `user.permissions-changed`) and the entity's name. `entity` is the entity
  type, `guid` the entity, `change` the kind of change (`created`, `edited`,
  `stock-changed` or `deleted`) and `by` the GUID of the user or service
  account that made it. The lines after `by` are the details of the event, such
  as `changed` (the fields an edit changed), `quantity`, `from` and `to`.
- **What depends on your permissions:** the service sends the name and the
  details only when your user may read them, with the same permissions the API
  requires (for example `ReadArticle` for an article's name and
  `ReadArticleEvents` for its details). Without them the block shows less. The
  CLI makes no API calls. A deleted entity still has its name. A stock change
  names the article, not the item.
- **Where it connects:** you only need the API address. The CLI asks the server
  where the real-time service is (`fargo server info` shows it), and honors
  `--server`. To override that, pass `--realtime-server`, or keep a URL with
  `fargo config set-realtime-server --url <url>`, which takes precedence over
  the server until `fargo config clear-realtime-server`.
- **Scripting:** `--json` writes each notification as received, one JSON object
  per line on standard output, as sent by the service. Connection messages go to
  standard error, so the output can be piped.
- **Sessions:** it uses your logged-in session or `--username`/`--password`, and
  refreshes the access token while it runs, so a long watch outlives the token.
- **Interruptions:** if the connection drops, it reconnects on its own and says
  so. Changes made while disconnected are not replayed.

## Next steps

- [Getting Started](getting-started.md) — point the CLI at a server and run your
  first commands.
- [Command Reference](reference/index.md) — every command and option.
