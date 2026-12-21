using Fargo.Application.Commands.Retention;
using Fargo.Application.Commands.Settings;
using Fargo.Application.Dtos.Retention;
using Fargo.Application.Dtos.Settings;
using Fargo.Application.Queries.Settings;
using Microsoft.Extensions.DependencyInjection;

namespace Fargo.Application.DependencyInjection;

public static class SettingServiceCollectionExtensions
{
    extension(IServiceCollection services)
    {
        /// <summary>
        /// The settings and the retention jobs that read them. The retention commands are system commands, exempt from
        /// audit.
        /// </summary>
        public IServiceCollection AddFargoSettingApplication() => services
        .AddFargoQueryHandler<SettingsQuery, IReadOnlyList<SettingDto>, SettingsQueryHandler>()
        .AddFargoQueryHandler<EventPublicationSettingsQuery, IReadOnlyList<EventPublicationSettingDto>, EventPublicationSettingsQueryHandler>()
        .AddFargoCommandHandler<SettingSetCommand, SettingSetCommandHandler>()
        .AddFargoCommandHandler<EventPublicationSetCommand, EventPublicationSetCommandHandler>()
        .AddFargoCommandHandler<PurgeExpiredEventsCommand, EventRetentionRunDto, PurgeExpiredEventsCommandHandler>()
        .AddFargoCommandHandler<CompactArticleStockCommand, ArticleStockCompactionDto, CompactArticleStockCommandHandler>()
        .AddFargoCommandHandler<PurgeExpiredAuditLogsCommand, RetentionResultDto, PurgeExpiredAuditLogsCommandHandler>();
    }
}
