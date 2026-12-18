namespace Fargo.Application.Dtos.Metadata;

/// <summary>
/// An error code the API reports in the <c>errorCode</c> extension of an error response.
/// </summary>
/// <param name="Parameters">The names of the values the error reports in the <c>parameters</c> extension.</param>
public sealed record ErrorCodeDto(string Code, string Description, IReadOnlyList<string> Parameters);
