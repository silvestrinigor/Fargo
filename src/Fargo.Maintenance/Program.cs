using Fargo.Application.DependencyInjection;
using Fargo.Infrastructure.DependencyInjection;
using Fargo.Maintenance.Options;
using Fargo.Maintenance.Services;
using Fargo.ServiceDefaults;

var builder = Host.CreateApplicationBuilder(args);

builder.AddFargoServiceDefaults();

builder.Services.AddFargoApplication();

builder.Services.AddFargoInfrastructure(builder.Configuration);

builder.Services.AddFargoSystemActor();

builder.Services
.AddOptions<IdempotencyKeyPurgeOptions>()
.Bind(builder.Configuration.GetSection(IdempotencyKeyPurgeOptions.SectionName))
.ValidateDataAnnotations()
.ValidateOnStart();

builder.Services.AddHostedService<IdempotencyKeyPurgeService>();

builder.Services
.AddOptions<OutboxPurgeOptions>()
.Bind(builder.Configuration.GetSection(OutboxPurgeOptions.SectionName))
.ValidateDataAnnotations()
.ValidateOnStart();

builder.Services.AddHostedService<OutboxPurgeService>();

builder.Services
.AddOptions<InboxPurgeOptions>()
.Bind(builder.Configuration.GetSection(InboxPurgeOptions.SectionName))
.ValidateDataAnnotations()
.ValidateOnStart();

builder.Services.AddHostedService<InboxPurgeService>();

builder.Services
.AddOptions<EventRetentionOptions>()
.Bind(builder.Configuration.GetSection(EventRetentionOptions.SectionName))
.ValidateDataAnnotations()
.ValidateOnStart();

builder.Services.AddHostedService<EventRetentionService>();

builder.Services
.AddOptions<AuditLogRetentionOptions>()
.Bind(builder.Configuration.GetSection(AuditLogRetentionOptions.SectionName))
.ValidateDataAnnotations()
.ValidateOnStart();

builder.Services.AddHostedService<AuditLogRetentionService>();

builder.Services
.AddOptions<ContainerMetricsOptions>()
.Bind(builder.Configuration.GetSection(ContainerMetricsOptions.SectionName))
.ValidateDataAnnotations()
.ValidateOnStart();

builder.Services.AddHostedService<ContainerMetricsService>();

builder.Services
.AddOptions<ShelfLifeOptions>()
.Bind(builder.Configuration.GetSection(ShelfLifeOptions.SectionName))
.ValidateDataAnnotations()
.ValidateOnStart();

builder.Services.AddHostedService<ShelfLifeService>();

var host = builder.Build();

host.Run();
