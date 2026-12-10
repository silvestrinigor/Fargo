using DotNet.Testcontainers.Containers;
using Fargo.Infrastructure.Outbox;
using Fargo.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;

namespace Fargo.Infrastructure.Tests.Common;

/// <summary>
/// Starts a throwaway PostgreSQL container (Docker required) with the full
/// schema migrated, for tests that need real PostgreSQL behavior such as raw
/// SQL, row locks, or <c>ExecuteDelete</c>.
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer container = new PostgreSqlBuilder("postgres:17")
        .Build();

    public string ConnectionString => container.GetConnectionString();

    public FargoDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<FargoDbContext>()
            .UseNpgsql(ConnectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history"))
            .UseSnakeCaseNamingConvention()
            .AddInterceptors(new OutboxSaveChangesInterceptor(TimeProvider.System))
            .Options;

        return new FargoDbContext(options);
    }

    public async Task InitializeAsync()
    {
        await container.StartAsync();

        await using var context = CreateContext();

        await context.Database.MigrateAsync();
    }

    /// <summary>
    /// Starts an empty database, for tests that apply the migrations themselves.
    /// </summary>
    public Task StartWithoutMigratingAsync() => container.StartAsync();

    /// <summary>
    /// Runs a script with <c>psql</c> inside the container.
    /// </summary>
    public Task<ExecResult> ExecScriptAsync(string script) => container.ExecScriptAsync(script);

    public Task DisposeAsync() => container.DisposeAsync().AsTask();
}
