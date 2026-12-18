var builder = DistributedApplication.CreateBuilder(args);

var environmentName = builder.Environment.EnvironmentName;

var postgres = builder
.AddPostgres("fargo-postgres")
.WithLifetime(ContainerLifetime.Persistent);

var databaseFargo = postgres.AddDatabase("fargo-database", "fargo");

// Broker for outbound integration events (published by the event publisher service).
var rabbitmq = builder
.AddRabbitMQ("fargo-rabbitmq")
.WithManagementPlugin()
.WithLifetime(ContainerLifetime.Persistent);

// Distributed cache for the web front end's sign-in sessions and chat history, so they survive a restart and work
// across instances. The data volume keeps Redis data on disk so chat history also survives a Redis/container restart.
var redis = builder
.AddRedis("fargo-redis")
.WithDataVolume()
.WithLifetime(ContainerLifetime.Persistent);

var migrator = builder
.AddDotnetProject("fargo-migration", "../Fargo.Migrator/Fargo.Migrator.csproj")
.WithEnvironment("ASPNETCORE_ENVIRONMENT", environmentName)
.WithEnvironment("DOTNET_ENVIRONMENT", environmentName)
.WithReference(databaseFargo)
.WaitFor(databaseFargo);

var initializer = builder
.AddDotnetProject("fargo-initializer", "../Fargo.Initializer/Fargo.Initializer.csproj")
.WithEnvironment("ASPNETCORE_ENVIRONMENT", environmentName)
.WithEnvironment("DOTNET_ENVIRONMENT", environmentName)
.WithReference(databaseFargo)
.WithReference(migrator)
.WaitForCompletion(migrator);

// Real-time push (SignalR). It does not wait for the broker: the hub serves
// connections while the broker is down and its consumer retries until it is up.
var realtime = builder
.AddDotnetProject("fargo-realtime", "../Fargo.RealtimeHub/Fargo.RealtimeHub.csproj", o => o.LaunchProfileName = "https")
.WithHttpHealthCheck("/health")
.WithEnvironment("ASPNETCORE_ENVIRONMENT", environmentName)
.WithEnvironment("DOTNET_ENVIRONMENT", environmentName)
.WithReference(databaseFargo)
.WithReference(rabbitmq)
.WithReference(migrator)
.WaitForCompletion(migrator);

var api = builder
.AddDotnetProject("fargo-api", "../Fargo.RestApi/Fargo.RestApi.csproj", o => o.LaunchProfileName = "https")
.WithHttpHealthCheck("/health")
.WithEnvironment("ASPNETCORE_ENVIRONMENT", environmentName)
.WithEnvironment("DOTNET_ENVIRONMENT", environmentName)
.WithReference(databaseFargo)
.WithReference(migrator)
.WithReference(initializer)
.WaitForCompletion(migrator)
.WaitForCompletion(initializer);

// MCP server over Streamable HTTP, consumed by the web front end's AI chat. It
// talks to the API as the caller, so each request carries that user's token;
// the service itself is internal (no external endpoint). It stays up regardless
// of whether the chat feature is switched on in the web app.
var mcp = builder
.AddDotnetProject("fargo-mcp", "../Fargo.Mcp/Fargo.Mcp.csproj")
.WithArgs("--transport", "http")
.WithHttpsEndpoint(env: "ASPNETCORE_HTTPS_PORTS")
.WithEnvironment("FARGO_SERVER", api.GetEndpoint("https"))
.WithHttpHealthCheck("/health")
.WithEnvironment("ASPNETCORE_ENVIRONMENT", environmentName)
.WithEnvironment("DOTNET_ENVIRONMENT", environmentName)
.WithReference(api)
.WaitFor(api);

// Blazor (Fluent UI) front end. Talks to the API and keeps sign-in sessions in Redis.
_ = builder
.AddDotnetProject("fargo-web", "../Fargo.Web/Fargo.Web.csproj", o => o.LaunchProfileName = "https")
.WithExternalHttpEndpoints()
.WithHttpHealthCheck("/health")
.WithEnvironment("ASPNETCORE_ENVIRONMENT", environmentName)
.WithEnvironment("DOTNET_ENVIRONMENT", environmentName)
.WithReference(api)
.WithReference(mcp)
.WithReference(redis)
.WaitFor(api)
.WaitFor(redis);

_ = builder
.AddDotnetProject("fargo-event-publisher", "../Fargo.OutboxRelay/Fargo.OutboxRelay.csproj")
.WithEnvironment("ASPNETCORE_ENVIRONMENT", environmentName)
.WithEnvironment("DOTNET_ENVIRONMENT", environmentName)
.WithReference(databaseFargo)
.WithReference(rabbitmq)
.WithReference(migrator)
.WaitFor(rabbitmq)
.WaitForCompletion(migrator);

// Inbound commands: applies the messages that trusted producers publish to the inbox queue, as the actor each message names.
_ = builder
.AddDotnetProject("fargo-inbox-worker", "../Fargo.InboxWorker/Fargo.InboxWorker.csproj")
.WithEnvironment("ASPNETCORE_ENVIRONMENT", environmentName)
.WithEnvironment("DOTNET_ENVIRONMENT", environmentName)
.WithReference(databaseFargo)
.WithReference(rabbitmq)
.WithReference(migrator)
.WaitFor(rabbitmq)
.WaitForCompletion(migrator);

// Housekeeping: deletes expired idempotency keys. Needs only the database, so it waits for neither the broker
// nor the other services.
_ = builder
.AddDotnetProject("fargo-maintenance", "../Fargo.Maintenance/Fargo.Maintenance.csproj")
.WithEnvironment("ASPNETCORE_ENVIRONMENT", environmentName)
.WithEnvironment("DOTNET_ENVIRONMENT", environmentName)
.WithReference(databaseFargo)
.WithReference(migrator)
.WaitForCompletion(migrator);

builder.Build().Run();
