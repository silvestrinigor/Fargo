using System.Text.Json.Serialization;

namespace Fargo.Application.Common.Paging;

/// <remarks>
/// Serialized by name, so a paged result shows the direction as text rather than a number.
/// </remarks>
[JsonConverter(typeof(JsonStringEnumConverter<SortDirection>))]
public enum SortDirection
{
    Ascending = 0,

    Descending = 1,
}
