using Fargo.Infrastructure.Tests.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Fargo.Infrastructure.Tests.Persistence;

/// <summary>
/// The migration that made the audit log type one per command and dropped the command name and actor type was
/// edited by hand to convert the rows, so both directions are checked against a database that already holds
/// audit logs.
/// </summary>
public sealed class ReshapeAuditLogsMigrationTests : IAsyncLifetime
{
    private const string BeforeMigration = "20261201131611_AddArticleUnitValueScoreAndIsActive";

    private static readonly Guid User = Guid.Parse("7a1c0000-0000-4000-8000-000000000001");
    private static readonly Guid Service = Guid.Parse("7a1c0000-0000-4000-8000-000000000002");

    private static readonly Guid ArticleCreateLog = Guid.Parse("7a1c0000-0000-4000-8000-0000000000a1");
    private static readonly Guid PermissionsLog = Guid.Parse("7a1c0000-0000-4000-8000-0000000000a2");
    private static readonly Guid UnknownCommandLog = Guid.Parse("7a1c0000-0000-4000-8000-0000000000a3");

    private readonly PostgresFixture postgres = new();

    public Task InitializeAsync() => postgres.StartWithoutMigratingAsync();

    public Task DisposeAsync() => postgres.DisposeAsync();

    [Fact]
    public async Task Migration_ShouldMoveEachAuditLogToTheTypeOfItsCommandAndBack()
    {
        await using var context = postgres.CreateContext();
        var migrator = context.GetService<IMigrator>();

        await migrator.MigrateAsync(BeforeMigration);

        // The interpolated values are this test's own GUID constants.
#pragma warning disable EF1002
        await context.Database.ExecuteSqlRawAsync(
            $"""
            INSERT INTO entities (guid, entity_type) VALUES ('{User}', 2), ('{Service}', 2);

            INSERT INTO actors (guid, actor_type, nameid, is_active, description)
            VALUES ('{User}', 1, 'alice', true, ''), ('{Service}', 2, 'svc', true, '');

            INSERT INTO audit_logs (guid, actor_guid, actor_type, audit_log_type, command_name, occurred_at, metadata)
            VALUES ('{ArticleCreateLog}', '{User}', 1, 1, 'ArticleCreateCommand', '2026-01-01T10:00:00Z', jsonb_build_object()),
                   ('{PermissionsLog}', '{Service}', 2, 16, 'ServiceAccountSetPermissionsCommand', '2026-01-02T10:00:00Z', jsonb_build_object()),
                   ('{UnknownCommandLog}', '{User}', 1, 2, 'RemovedCommand', '2026-01-03T10:00:00Z', jsonb_build_object());
            """);
#pragma warning restore EF1002

        // Migrate up to the last migration before the audit-log cleanup (which removes the Legacy type and the
        // is_llm_request column). This keeps the test focused on the ReshapeAuditLogs conversion it checks.
        await migrator.MigrateAsync("20261217140127_AddSystemActor");

        Assert.Equal(101, await TypeOfAsync(context, ArticleCreateLog));
        Assert.Equal(604, await TypeOfAsync(context, PermissionsLog));
        Assert.Equal(99, await TypeOfAsync(context, UnknownCommandLog));

        // Existing rows came from HTTP requests, with no address and no LLM flag.
        Assert.Equal(3, await ScalarAsync(context, "SELECT count(*)::integer AS \"Value\" FROM audit_logs WHERE source_type = 1 AND ip_address IS NULL AND NOT is_llm_request"));

        await migrator.MigrateAsync(BeforeMigration);

        Assert.Equal(1, await ScalarAsync(context, $"SELECT audit_log_type AS \"Value\" FROM audit_logs WHERE guid = '{ArticleCreateLog}' AND command_name = 'ArticleCreateCommand' AND actor_type = 1"));
        Assert.Equal(16, await ScalarAsync(context, $"SELECT audit_log_type AS \"Value\" FROM audit_logs WHERE guid = '{PermissionsLog}' AND command_name = 'ServiceAccountSetPermissionsCommand' AND actor_type = 2"));
        Assert.Equal(1, await ScalarAsync(context, $"SELECT count(*)::integer AS \"Value\" FROM audit_logs WHERE guid = '{UnknownCommandLog}' AND command_name = 'Legacy'"));
    }

    private static Task<int> TypeOfAsync(DbContext context, Guid auditLog)
#pragma warning disable EF1002
        => ScalarAsync(context, $"SELECT audit_log_type AS \"Value\" FROM audit_logs WHERE guid = '{auditLog}'");
#pragma warning restore EF1002

    private static async Task<int> ScalarAsync(DbContext context, string sql)
#pragma warning disable EF1002
        => await context.Database.SqlQueryRaw<int>(sql).SingleAsync();
#pragma warning restore EF1002
}
