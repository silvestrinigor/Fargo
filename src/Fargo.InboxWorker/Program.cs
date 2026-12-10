using Fargo.Application.Common.Actors;
using Fargo.Application.Common.Requests;
using Fargo.Application.DependencyInjection;
using Fargo.Application.Inbox;
using Fargo.Infrastructure.DependencyInjection;
using Fargo.ServiceDefaults;

var builder = Host.CreateApplicationBuilder(args);

builder.AddFargoServiceDefaults();

builder.Services.AddFargoApplication();

builder.Services.AddFargoInfrastructure(builder.Configuration);

// The actor and the origin of a command come from the message, not from an HTTP request. These registrations replace the
// HTTP ones that AddFargoInfrastructure added, and resolve to the one context the processor fills in for each message.
builder.Services.AddScoped<ICurrentActor>(sp => sp.GetRequiredService<InboxExecutionContext>());

builder.Services.AddScoped<IRequestContext>(sp => sp.GetRequiredService<InboxExecutionContext>());

// The broker is required here, so its health check stays on: without it the worker has nothing to do.
builder.AddRabbitMQClient("fargo-rabbitmq");

builder.Services.AddFargoInboxConsumer(builder.Configuration);

var host = builder.Build();

host.Run();
