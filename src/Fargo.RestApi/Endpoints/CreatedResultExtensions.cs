using Microsoft.AspNetCore.Http.Extensions;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Fargo.RestApi.Endpoints;

internal static class CreatedResultExtensions
{
    /// <summary>
    /// A 201 whose <c>Location</c> is the new resource under the collection the request was sent to:
    /// <c>POST /v1/articles</c> locates <c>/v1/articles/{guid}</c>, which is the get-by-guid endpoint of the
    /// same group.
    /// </summary>
    public static Created<T> CreatedChild<T>(this HttpRequest request, Guid guid, T value)
    {
        var child = new PathString($"{request.Path.Value?.TrimEnd('/')}/{guid}");

        return TypedResults.Created(UriHelper.BuildRelative(request.PathBase, child), value);
    }
}
