using Fargo.Application.Abstractions;
using Fargo.Application.Dtos.Metadata;
using Fargo.Core.Common;

namespace Fargo.Application.Queries.Metadata;

/// <summary>
/// The error codes the API reports in the <c>errorCode</c> extension of an error response, with what each
/// means and the names of the values it reports in the <c>parameters</c> extension.
/// </summary>
public sealed record ErrorCodesQuery : IQuery<IReadOnlyList<ErrorCodeDto>>;

/// <remarks>
/// The codes are compiled into the application, so no persistence is involved and the result never changes
/// while the process runs.
/// </remarks>
public sealed class ErrorCodesQueryHandler : IQueryHandler<ErrorCodesQuery, IReadOnlyList<ErrorCodeDto>>
{
    private static readonly IReadOnlyList<ErrorCodeDto> codes =
        [.. FargoErrorCodes.All.Select(c => new ErrorCodeDto(c.Code, c.Description, c.Parameters))];

    public Task<IReadOnlyList<ErrorCodeDto>> HandleAsync(ErrorCodesQuery query, CancellationToken cancellationToken = default)
        => Task.FromResult(codes);
}
