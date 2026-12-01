# Fargo task plan

The original task notes are the `*.txt` files in this folder. They are unchanged. Each one is analyzed
against the code in `tasks/plan/NN-*.md`, which holds the verdict, the current state of the code, the
implementation steps and the tests. Do the plans in numeric order; the order follows the dependencies.

The analysis was done on the code at commit `f489ba70` (server in `src/Fargo.*`, clients in `src/Fargo.Client`,
`src/Fargo.Cli`, `src/Fargo.Mcp`).

## Definition of done (applies to every plan)

1. Core rule in `Fargo.Core` with unit tests in `tests/Fargo.Core.Tests`.
2. Command or query handler in `Fargo.Application` with tests in `tests/Fargo.Application.Tests`.
   Every new command is added to `AuditLogTypeResolver` (it throws on an unmapped command).
   Handlers check the permission first, then partition access, like the existing handlers.
3. EF configuration and a migration in `src/Fargo.Infrastructure/Migrations`. A new enum gets a reference table
   through `EnumLookup<T>` and `HasEnumForeignKey`, like the existing enums. Enum members are append-only.
   Back up or script existing data; the migration must keep existing rows valid.
4. Endpoint in `src/Fargo.Api/Endpoints`, with `WithSummary`/`WithDescription`. List endpoints use
   `Page`, `Limit` and `Sort`. A retryable POST takes an `Idempotency-Key`.
5. Regenerate the Kiota client with `scripts/generate-http-client.sh`, then update `Fargo.Cli` and `Fargo.Mcp`
   (tools, renderers, tests in `Fargo.Cli.Tests` and `Fargo.Mcp.Tests`).
6. Docs: `docs/concepts`, `docs/server`, `docs/cli/reference`, `docs/web-api`, `docs/mcp`. Follow
   `.kiro/steering/writing-documentation.md` and `code-documentation.md`. Regenerate the CLI and REST docs with
   `scripts/generate-cli-docs.sh` and `scripts/generate-rest-api-docs.sh`.
7. Commit messages and branch names follow `docs/contributing`. Use `!` for breaking changes.

## Order of work

| # | Plan | Original task(s) | Verdict |
|---|------|------------------|---------|
| **Phase 1: small independent fixes** | | | |
| 01 | time-provider | all_date_time_info_using_time_provider | Done. |
| 02 | audit-logs-sort-and-default-order | audit_logs_query_order_by_descending_by_default, audit_logs_query_should_have_sort_param_option | Done. Merged. |
| 03 | paged-result-sort-information | paged_result_should_have_sort_information | Valid. Breaking client change. |
| 04 | read-action-types | read_entities_action_types | Valid. Needs a migration for existing roles. |
| 05 | item-events-append-only | item_events_append_only | Done: verified, tested, documented. |
| **Phase 2: audit log v2 (ship as one migration)** | | | |
| 06 | audit-logs-actor-related | audit_logs_are_actor_related | Done: docs fixed. |
| 07 | audit-log-remove-actor-type | audit_log_dont_need_save_actor_type | Valid. The `actorType` filter needs a join. |
| 08 | audit-logs-command-based | audit_logs_command_based | Valid with a caveat (enum ids must be stable). |
| 09 | request-audit-metadata | new_request_audit_metadatas | Valid. `SourceType` must exist before the inbox. |
| **Phase 3: event model** | | | |
| 10 | events-entity-related | event_are_entity_related | Valid, but the rename needs a decision. |
| 11 | article-deletion-removes-events | article_deletion_removes_all_item_events_... | Valid. Needs the cascade from plan 10. |
| 12 | event-based-items-always-in-container | item_event_based_dont_exist_outiside_container | Valid. Breaks null-container events and supply orders. |
| 13 | item-events-remove-container-fks | remove_item_events_from_to_container_relation | Valid. Do it after plan 12. |
| 14 | actor-information-in-events | actor_information_in_events | Valid. |
| **Phase 4: entity events** | | | |
| 15 | article-active-inactive | article_inactive_implementation | Valid. Do it before article events. |
| 16 | events-framework-and-article-events | article_events | Valid. Defines the pattern for the next plan. |
| 17 | user-usergroup-serviceaccount-partition-events | user_events, user_group_events, service_account_events, partition_events | Valid. Same pattern as plan 16. |
| **Phase 5: settings, retention, outbox** | | | |
| 18 | settings-and-events-retention | events_retation_period | Valid, but retention can corrupt stock. See the plan. |
| 19 | audit-logs-retention | audit_logs_retention_period | Valid. Reuses plan 18. |
| 20 | outbox-parity-with-events | outbox_events_should_be_similar_to_the_entity_events | Valid. Replaces the article-only detector. |
| 21 | actor-in-outbox-messages | add_actor_guid_information_in_outbox_messages | Valid. Schema bump. |
| **Phase 6: units and capacity** | | | |
| 22 | defined-unit-types | defined_mass_unit_types, defined_length_unit_types | Valid. Must come before capacity math. |
| 23 | article-unit-relative-value | article_unit_relative_value | Valid. Independent, small. |
| 24 | container-max-mass-enforcement | (new, from FEATURE-GAPS quick wins) | `MaxMass` is never enforced. |
| 25 | container-usage-information | container_usage_information | Valid. Simplify the task table. |
| 26 | container-capacity-events | container_capacity_change_event_and_outbox_message | Valid. Depends on 16, 20, 25. |
| 27 | container-area-capacity | article_container_area_capacity | Valid but needs a definition of area. |
| **Phase 7: item lifecycle** | | | |
| 28 | item-lost-found | item_operations_implementation | Valid. Drop the background operation. |
| 29 | shelf-life-service | new_shelflife_service | Blocked: items have no creation date. |
| **Phase 8: integration** | | | |
| 30 | inbox-pattern | implement_inbox_pattern | Valid. Last, it needs most of the above. |

## Findings that change the tasks

- **Docs are stale in two places.** `docs/concepts/audit-logs.md` says audit logs inherit partitions of the
  audited entity. The code (`AuditLog`, `AuditLogAccessScope`, `AuditLogConfiguration`) scopes them by actor
  and cascades on actor delete. `FEATURE-GAPS.md` GAP-01 says there are no order flows, but `SupplyOrder`
  exists with place, receive, cancel and close.
- **`item events append-only` is already true.** No endpoint updates or deletes an event. The CLI command
  `fargo item event delete` and the MCP tool `fargo_item_events_delete` record a *deletion event*; they do not
  delete an event. Their names are confusing; rename the help text.
- **`ReadAuditLogs` is never enforced.** The audit log queries only apply the actor visibility scope; no handler calls
  `ThrowIfPermissionDenied(ActionType.ReadAuditLogs)`. The docs said otherwise and now state the real behavior.
  Decide whether to enforce it (it locks out actors that have no grant, so it needs the permission migration of plan 04).
- **Event retention can break stock.** Event-tracked stock is computed by summing `item_events`
  (`ItemRepository.GetEventInventoryInfoByGuidAsync`, `ArticleRepository.GetEventInventoryInfoByGuidAsync`).
  Deleting old events changes today's stock. Plan 18 requires a compaction step.
- **Shelf life has no input date.** `Article.ShelfLife` exists, but `Item` has no creation date and
  `Entity` has no timestamps. Computing expiry from the creation `ItemEvent` breaks once events are purged.
  Plan 29 adds `Item.CreatedAt`.
- **Units are stored as JSON.** `MassJsonConverter` writes `{ "value": 2.5, "unit": "kg" }` to jsonb, in the unit
  the caller used. Summing container mass in SQL needs a base unit. Plan 22 must precede plan 25.
- **`ArticleContainer.MaxMass` is never checked.** Plan 24 closes this before the usage endpoint.
- **Supply-order receiving can create a container-less event** (`SupplyOrderReceiveCommand`). That conflicts with
  plan 12.
- **`Event.OccuredAt` is misspelled** (`OccurredAt` elsewhere). Fix it in plan 01 because plan 01 touches the
  same property; it is a column rename, so keep the API field as is or version it.
- **Only article events reach the outbox today** (`ArticleEventDetector`, `OutboxSaveChangesInterceptor`,
  `ArticleEventMessage`). Plans 16, 17, 20 generalize this.

## Decisions needed from you

1. **Plan 10:** keep the type name `ItemEvent` and move the path to `/item-events` (recommended), or rename it
   to article events at `/article-item-events` as the task says. An item event can belong to an entity-tracked
   item, which outlives nothing but its article, so "article item event" is accurate but long.
2. **Plan 12:** how to treat existing rows whose origin or destination is null. Recommended: leave history as is,
   enforce the rule only for new events.
3. **Plan 18:** retention for event-tracked stock events. Recommended: compact into an opening-balance event, never
   a plain delete.
4. **Plan 28:** synchronous lost/found in one transaction (recommended) or the background operation from the task.
5. **Plan 27:** what "area" means. Recommended: footprint of the base face, `X * Y` of the article dimension.

## Not planned

`FEATURE-GAPS.md` items (replenishment, lots, cycle counts, costing, and so on) are not in `tasks/`. Plan 24 is the
only item taken from it.
