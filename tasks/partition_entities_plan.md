# Plan: one query for all entities in a partition

## Goal

Query the entities of different types placed in a partition through one endpoint and one repository query. The Entities topic of the Partitions page in Fargo.Web then shows a single list instead of one list per kind.

## Current state

- `PartitionEntityList.razor` renders one kind at a time (`PartitionEntityKind`: Article, Item, User, UserGroup). `PartitionEntitiesService` calls four endpoints (`/articles`, `/items`, `/users`, `/user-groups`) with `ChildOfAnyOfThesePartitions = [partition]`.
- Each endpoint has its own query handler, permission check (`ReadArticle`, `ReadItem`, `ReadUser`, `ReadUserGroup`) and repository query. Each repository filters with `WherePartitionAccessible` (`PartitionFilterExtensions`) over its own link table: `Article.Partitions`, `Item.Partitions`, `User.Actor.Partitions`, `UserGroup.Partitions`.
- Service accounts (`Actor.Partitions`) and supply orders (`order.Partitions`) are also partitioned but not shown in the page today.
- Items have no name. The web resolves it from the article name through `NameResolver`.

## Decisions to confirm

0. Detail lookup in the web: add a `guids` filter to the four list endpoints (a), or one GET per entity (b). Proposed: (a).

1. Kinds in the list. Proposed: Article, Item, User, UserGroup (parity with today). ServiceAccount and SupplyOrder can be added later by adding one branch to the union. Confirm whether to include them now.
2. Direct placement only (as today) or also descendant partitions. Proposed: direct only, same semantics as `childOfAnyOfThesePartitions`.
3. Permission model. Proposed: the endpoint requires no single permission. It returns each kind only if the actor holds that kind's read permission (`ReadArticle`, `ReadItem`, `ReadUser`, `ReadUserGroup`), and silently skips the others. The caller must be able to read the partition itself (`ReadPartition`). Alternative: require all permissions and return 403 otherwise. The skip approach keeps the page usable for restricted actors.
4. Item default visibility. `ItemRepository` hides lost items and items in lost containers unless a status is requested. Proposed: the unified query applies the same rule to the Item branch so counts match `/items`.

## API shape

`GET /api/v1/partitions/{partitionGuid}/entities`

Query: `page`, `limit`, `search`, `types` (optional array to filter kinds), `sort`.

Response: `PagedResult<PartitionEntityDto>`

```
PartitionEntityDto
  Guid          Guid
  EntityType    EntityType   // Article | Item | User | UserGroup
```

The DTO carries only the identity and the type. The endpoint answers "which entities are in this partition, in what order". Names, status and badges come from the existing per-type endpoints (see Fargo.Web).

Search and sort still run in the database inside the repository query, over each kind's own fields (article name, user nameid, group nameid, item's article external id). Sort: by that name, then `EntityType`, then `Guid` as a stable tie-break, so paging is deterministic. The name is used for ordering only and is not returned.
## Repository query

New `IPartitionEntityQueryRepository` in `Fargo.Application/Persistence/Repositories`:

```csharp
Task<PagedResult<PartitionEntityDto>> GetManyInfoAsync(
    Guid partitionGuid,
    IReadOnlySet<EntityType> types,   // already narrowed by permission
    Pagination pagination,
    Sort? sort,
    string? search,
    CancellationToken ct);
```

Implementation in `Fargo.Infrastructure/Persistence/Repositories/PartitionEntityRepository.cs`:

- One projection per kind to `(Guid, EntityType, SortName)`, mapped to `PartitionEntityDto` after paging, each filtered with `WherePartitionAccessible(new[] { partitionGuid }, ...)` and the kind's existing search rule (`ApplySearch`; reuse or extract the per-repository search helpers rather than duplicate them).
- Combine with `Concat` (SQL `UNION ALL`), then `OrderBy`, `Skip`/`Take` and `CountAsync` on the combined query so paging and total count are done in the database.
- Verify EF Core/Npgsql translates the union with the item-to-article join. If it does not, fall back to a raw SQL `UNION ALL` (the repository already uses raw SQL for item location).
- Index check: `article_partitions`, `item_partitions`, `actor_partitions`, `user_group_partitions` should have an index on `partition_guid`. Add a migration only if the check shows one is missing.

## Application layer

- `PartitionEntitiesQuery(Guid PartitionGuid, Pagination, Sort?, string? Search, IReadOnlySet<EntityType>? Types)` and its handler in `Fargo.Application/Queries/Partitions`.
- Handler: resolve actor, require `ReadPartition`, confirm the partition is within `actor.PartitionAccessGuids` (404 otherwise, same as `PartitionSingleQuery`), compute the allowed kinds from the actor's permissions, intersect with `Types`, call the repository.
- Register in `PartitionServiceCollectionExtensions` and the infrastructure DI.
- If `EntityType` does not exist yet, add it in `Fargo.Application/Dtos/Partitions`. Check `EntityKind` in Fargo.Web (`ReferenceHelp`) before adding a second enum with the same meaning.

## REST API

- Add `GET /{partitionGuid:guid}/entities` in `PartitionEndpoints.cs` with `WithName("GetPartitionEntities")`, summary and description in the style of the existing endpoints. Produces 200 and 404.
- Regenerate the Kiota client with `scripts/generate-http-client.sh` (`Fargo.Client/Generated`). Do not hand-edit generated files.
- Update `docs/web-api` if the reference is generated from the OpenAPI document; otherwise add the endpoint by hand.

## Fargo.Web

- ``PartitionEntitiesService.ListAsync(partitionGuid, search, types, page, limit)`` calls the new endpoint, then loads the details of that page: it groups the returned guids by ``EntityType`` and reads each group from its existing endpoint, then rebuilds the rows in the order the endpoint returned. Articles and item article names go through ``NameResolver.ArticlesAsync``.
- Detail lookup needs a batch read, which does not exist yet. The list endpoints (``/articles``, ``/items``, ``/users``, ``/user-groups``) have no ``guids`` filter. Options: (a) add an optional ``guids`` query parameter to those four list endpoints and repositories (preferred, 4 calls per page at most); (b) one ``GET`` per entity (up to 50 calls per page, no backend change). Needs a decision.
- An entity the actor cannot read any more between the two calls is shown as a restricted row (``ReferenceState``), as items are today.
- `PartitionEntityRow` gets an `EntityType` field. `PartitionEntityKind` is replaced by the shared type enum, or kept only as the filter value.
- `PartitionEntityList.razor`: one list, one search box, one count. Each row shows a type icon (box, tag, person, people, matching today's icons), the name, detail text and the existing badges. Item rows link to `/items/{guid}`, article rows to `/articles/{guid}`.
- Optional type filter (checkbox or chip group, grayscale per the `fargo-web` skill) that sends `types`. Skipped in the first pass if the user does not want it.
- Update `PartitionDetailsPane.razor` so it renders one `PartitionEntityList` instead of one per kind.
- Localization: replace the `Entities_{Kind}_*` keys with a combined set (`Entities_Title`, `Entities_Search`, `Entities_Count` plural, `Entities_Empty`, plus a per-type label key). Update every resource file for the supported cultures.
- Keep the existing 50-row "load more" paging.

## Other surfaces (small, same query)

- CLI: `fargo partitions entities <partitionGuid>` (list command next to `ListPartitionsCommand`).
- MCP: `PartitionTools` gets a list-entities tool. The tool list appears in the Fargo MCP server, so mirror naming used by the existing tools.
- Both are optional for this task. Confirm before doing them.

## Tests

- `Fargo.Application.Tests`: handler returns only the kinds the actor may read; 404 for an inaccessible partition; `Types` narrows the result; missing `ReadPartition` is denied.
- `Fargo.Infrastructure.Tests`: repository against Postgres with seeded entities of all four kinds across two partitions. Check direct-placement-only, search per kind, ordering stability across pages, total count, lost-item hiding.
- `Fargo.RestApi.Tests`: route, status codes, paging parameters, response shape.
- `Fargo.Web.Tests`: service maps the response to rows; list renders mixed rows, empty state, no-match state, load more.
- `Fargo.Client.Tests`: only if the client has hand-written parts that touch this.

## Order of work

1. Confirm the decisions above, including how the web loads details (option a or b).
2. DTO and `EntityType`, repository interface, repository implementation, and repository tests.
3. Query, handler, DI, and handler tests.
4. Endpoint, endpoint tests, Kiota regeneration, docs.
5. Web service, list component, details pane, localization, web tests.
6. Optional CLI and MCP.
7. Run the full test suite and the SonarQube quality gate on the branch.

## Risks

- EF translation of a `Concat` across four different entity shapes may fail or produce slow SQL. Mitigation: prototype the repository query first (step 2) and fall back to raw SQL.
- Search semantics differ per kind (item search matches the article external id). The unified search will keep each kind's rule, so a term can match different fields per kind. Document this in the endpoint description.
- Count per page can include kinds the actor cannot read if the permission skip is wrong. Cover with a handler test.
