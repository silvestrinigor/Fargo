using Fargo.Application.Abstractions;
using Fargo.Application.Dtos.Articles;
using Fargo.Core.Informations;

namespace Fargo.Application.Queries.Articles;

public sealed record ArticleByExternalIdQuery(ExternalId ArticleExternalId) : IQuery<ArticleDto?>;
