using Fargo.Infrastructure.Tests.Common;

namespace Fargo.Infrastructure.Tests.Sql;

/// <summary>
/// Runs every script in <c>scripts/sql</c> against a migrated database with <c>psql</c>, so a script that no longer
/// matches the schema fails here instead of when someone needs it.
/// </summary>
public class SqlHelperTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    // Values for the variables a script requires. A script that needs one not listed here makes the test fail.
    private const string RequiredVariables = """
        \set actor admin
        \set type ArticleCreate
        \set network 10.0.0.0/8
        \set key Name
        \set table items
        \set guid 6b2f3c1e-9a4d-4e7b-8c5f-1d2e3f4a5b6c
        \set kind Item
        \set article 6b2f3c1e-9a4d-4e7b-8c5f-1d2e3f4a5b6c
        \set container 6b2f3c1e-9a4d-4e7b-8c5f-1d2e3f4a5b6c
        \set item 6b2f3c1e-9a4d-4e7b-8c5f-1d2e3f4a5b6c
        \set user_group warehouse
        \set supply_order PO-1

        """;

    public static TheoryData<string> Scripts()
    {
        var root = Path.Combine(AppContext.BaseDirectory, "Sql", "scripts");

        var files = Directory.GetFiles(root, "*.sql", SearchOption.AllDirectories);

        Assert.NotEmpty(files);

        var data = new TheoryData<string>();

        foreach (var file in files.Order())
        {
            data.Add(Path.GetRelativePath(root, file).Replace('\\', '/'));
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Scripts))]
    public async Task Script_RunsAgainstTheMigratedSchema(string relativePath)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Sql", "scripts", relativePath);

        var script = "\\set ON_ERROR_STOP on\n" + RequiredVariables + File.ReadAllText(path);

        var result = await postgres.ExecScriptAsync(script);

        Assert.True(result.ExitCode == 0, $"{relativePath} failed: {result.Stderr}");
        Assert.DoesNotContain("Set the", result.Stdout);
    }
}
