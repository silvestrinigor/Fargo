---
inclusion: fileMatch
fileMatchPattern: "src/Fargo.RestApi/**/*.cs"
---

# REST API endpoints

Conventions for `src/Fargo.RestApi`. Follow them when adding or editing endpoints.

## Naming

- One static class per resource, named `<Name>Endpoints` in `Endpoints/<Name>Endpoints.cs`
  (`ArticleEndpoints`, `ArticleEventEndpoints`). Do not use the `EndpointRouteBuilderExtension` suffix.
- The entry method is `Map<Name>Endpoints(this IEndpointRouteBuilder builder)`, called from `Program.cs`.
- Helper classes follow the same style: `CreatedResults`, `IdempotencyEndpoints`, `VersionedEndpoints`.

## Structure

- Do not use `#region` / `#endregion`.
- Register routes directly in the entry method. Do not add private `MapX` wrappers that only register
  one route, and do not add `Map<Name>Group` wrappers.
- Keep the handler as a private static method (`GetArticleByGuidAsync`) below the entry method, in
  the same order as the routes.
- Create the group with `builder.MapAuthenticatedGroup("Articles", "/articles")`. It applies
  versioning, `RequireAuthorization`, the tag (same as the api name) and the `general-authenticated`
  rate limit. Use `MapVersionedGroup` directly only for anonymous endpoints (`IdentityEndpoints`).
- Remove private methods that have no references.

## Formatting

Put the first call on the same line as `group` and each chained call on its own line, indented 4
spaces from `group`. End the last call with `;`.

```csharp
group.MapDelete("/{articleGuid:guid}", DeleteArticleAsync)
    .WithName("DeleteArticle")
    .WithSummary("Deletes an article")
    .WithDescription("Deletes the specified article from the system.")
    .Produces(StatusCodes.Status204NoContent);
```

Do not write `group` alone on a line followed by calls at the same indent.

## Whitespace

- One blank line between members and statements groups, never more.
- No blank line before a closing `}` (between the last method and the end of the class too).
- Every file ends with exactly one newline.

## Checks

- Rebuild `Fargo.RestApi` with `--no-incremental`. It regenerates `Fargo.RestApi.json`. A refactor
  that is not meant to change the API must leave that file with no git diff.
