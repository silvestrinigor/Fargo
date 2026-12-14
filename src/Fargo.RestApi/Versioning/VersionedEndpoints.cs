using Asp.Versioning;

namespace Fargo.RestApi.Versioning;

public static class VersionedEndpoints
{
    /// <summary>
    /// Version 1 is the baseline every endpoint starts at; a later version is introduced per endpoint only when
    /// that endpoint gets a breaking change.
    /// </summary>
    public static readonly ApiVersion V1 = new(1);

    /// <summary>
    /// Creates a route group under the <c>/v{version}</c> segment, declaring the versions its endpoints implement
    /// (default <see cref="V1"/>). <paramref name="apiName"/> groups the endpoints in the API explorer.
    /// </summary>
    public static RouteGroupBuilder MapVersionedGroup(
        this IEndpointRouteBuilder builder,
        string apiName,
        string path,
        params ApiVersion[] versions)
    {
        var effectiveVersions = versions.Length == 0 ? [V1] : versions;

        var versionSet = builder.NewApiVersionSet(apiName);

        foreach (var version in effectiveVersions)
        {
            versionSet.HasApiVersion(version);
        }

        var normalizedPath = path.StartsWith('/') ? path[1..] : path;

        var group = builder
            .MapGroup($"/v{{version:apiVersion}}/{normalizedPath}")
            .WithApiVersionSet(versionSet.Build());

        foreach (var version in effectiveVersions)
        {
            group.HasApiVersion(version);
        }

        // Errors every endpoint can return, so the OpenAPI document and the generated clients describe them
        // once here. Endpoints declare only the errors specific to them (404, 409, 422).
        group
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        return group;
    }

    /// <summary>
    /// A versioned group for endpoints that require an authenticated caller: authorization, the API explorer
    /// tag (the same as <paramref name="apiName"/>) and the general authenticated rate limit.
    /// </summary>
    public static RouteGroupBuilder MapAuthenticatedGroup(
        this IEndpointRouteBuilder builder,
        string apiName,
        string path)
        => builder
            .MapVersionedGroup(apiName, path)
            .RequireAuthorization()
            .WithTags(apiName)
            .RequireRateLimiting("general-authenticated");
}
