using Microsoft.EntityFrameworkCore.Migrations;

namespace Fargo.Infrastructure.Migrations;

/// <summary>
/// Migration helpers for the trigger that removes the <c>events</c> row of a deleted <c>item_events</c> row.
/// </summary>
/// <remarks>
/// <c>item_events</c> is the derived table of a table-per-type mapping: its key is a foreign key to
/// <c>events</c> that cascades from the base row down. Deleting an article cascades to its <c>item_events</c>
/// rows only, so without this trigger the base <c>events</c> rows would stay behind with no event data.
/// </remarks>
internal static class ItemEventBaseRowTriggerMigrationExtensions
{
    private const string TriggerName = "tr_item_events_delete_base_row";
    private const string FunctionName = "fn_item_events_delete_base_row";

    public static void CreateItemEventBaseRowTrigger(this MigrationBuilder migrationBuilder)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);

        // When the delete starts from the base row, that row is already gone and this deletes nothing.
        migrationBuilder.Sql(
            $"""
            CREATE FUNCTION {FunctionName}() RETURNS trigger AS $$
            BEGIN
                DELETE FROM events WHERE guid = OLD.guid;
                RETURN OLD;
            END;
            $$ LANGUAGE plpgsql;
            """);

        migrationBuilder.Sql(
            $"""
            CREATE TRIGGER {TriggerName}
            AFTER DELETE ON item_events
            FOR EACH ROW EXECUTE FUNCTION {FunctionName}();
            """);
    }

    public static void DropItemEventBaseRowTrigger(this MigrationBuilder migrationBuilder)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);

        migrationBuilder.Sql($"DROP TRIGGER IF EXISTS {TriggerName} ON item_events;");
        migrationBuilder.Sql($"DROP FUNCTION IF EXISTS {FunctionName}();");
    }
}