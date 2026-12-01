using Microsoft.EntityFrameworkCore.Migrations;

namespace Fargo.Infrastructure.Migrations;

/// <summary>
/// Migration helpers for the trigger that removes the <c>events</c> row of a deleted row of an event table.
/// </summary>
/// <remarks>
/// Each kind of event has its own derived table whose key is a foreign key to <c>events</c> that cascades from the
/// base row down. Deleting the owner of the events (an article, for example) cascades to the derived rows only, so
/// without this trigger the base <c>events</c> rows would stay behind with no event data. See
/// <see cref="ItemEventBaseRowTriggerMigrationExtensions"/> for the first table that got it.
/// </remarks>
internal static class EventBaseRowTriggerMigrationExtensions
{
    private const string FunctionName = "fn_delete_event_base_row";

    public static void CreateEventBaseRowTrigger(this MigrationBuilder migrationBuilder, string table)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);
        ArgumentException.ThrowIfNullOrWhiteSpace(table);

        // When the delete starts from the base row, that row is already gone and this deletes nothing.
        migrationBuilder.Sql(
            $"""
            CREATE OR REPLACE FUNCTION {FunctionName}() RETURNS trigger AS $$
            BEGIN
                DELETE FROM events WHERE guid = OLD.guid;
                RETURN OLD;
            END;
            $$ LANGUAGE plpgsql;
            """);

        migrationBuilder.Sql(
            $"""
            CREATE TRIGGER tr_{table}_delete_base_row
            AFTER DELETE ON {table}
            FOR EACH ROW EXECUTE FUNCTION {FunctionName}();
            """);
    }

    public static void DropEventBaseRowTrigger(this MigrationBuilder migrationBuilder, string table)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);
        ArgumentException.ThrowIfNullOrWhiteSpace(table);

        migrationBuilder.Sql($"DROP TRIGGER IF EXISTS tr_{table}_delete_base_row ON {table};");
    }
}