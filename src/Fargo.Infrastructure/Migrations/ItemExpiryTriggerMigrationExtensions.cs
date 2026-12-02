using Microsoft.EntityFrameworkCore.Migrations;

namespace Fargo.Infrastructure.Migrations;

/// <summary>
/// Migration helpers for the trigger that keeps the expiry of items in step with the shelf life of their article.
/// </summary>
internal static class ItemExpiryTriggerMigrationExtensions
{
    private const string Function = "fn_items_move_expiry";
    private const string Trigger = "tr_items_move_expiry";

    /// <summary>
    /// Moves the expiry of the items of an article when its shelf life changes: the production date plus the new shelf
    /// life, or none when the article has no shelf life any more. Items already reported stay reported.
    /// </summary>
    /// <remarks>
    /// The shelf life is stored as ticks of 100 nanoseconds.
    /// </remarks>
    public static void CreateItemExpiryTrigger(this MigrationBuilder migrationBuilder)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);

        migrationBuilder.Sql(
            $"""
            CREATE FUNCTION {Function}() RETURNS trigger AS $$
            BEGIN
                IF OLD.shelf_life IS DISTINCT FROM NEW.shelf_life THEN
                    UPDATE items
                    SET expires_at = CASE
                        WHEN produced_at IS NOT NULL AND NEW.shelf_life IS NOT NULL
                        THEN produced_at + (NEW.shelf_life / 10) * interval '1 microsecond'
                    END
                    WHERE article_guid = NEW.guid;
                END IF;

                RETURN NULL;
            END;
            $$ LANGUAGE plpgsql;
            """);

        migrationBuilder.Sql(
            $"""
            CREATE TRIGGER {Trigger}
            AFTER UPDATE OF shelf_life ON articles
            FOR EACH ROW EXECUTE FUNCTION {Function}();
            """);
    }

    public static void DropItemExpiryTrigger(this MigrationBuilder migrationBuilder)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);

        migrationBuilder.Sql($"DROP TRIGGER IF EXISTS {Trigger} ON articles;");
        migrationBuilder.Sql($"DROP FUNCTION IF EXISTS {Function}();");
    }
}