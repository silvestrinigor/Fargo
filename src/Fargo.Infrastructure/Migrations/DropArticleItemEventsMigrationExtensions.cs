using Microsoft.EntityFrameworkCore.Migrations;

namespace Fargo.Infrastructure.Migrations;

/// <summary>
/// Data steps of the removal of the article item events, whose stock is now in container-owned item events.
/// </summary>
internal static class DropArticleItemEventsMigrationExtensions
{
    /// <summary>
    /// Removes what still uses the values the migration deletes from the reference tables: the article item events
    /// (event type 0), the event retention set for them, and the permission to read them (action type 19).
    /// </summary>
    /// <remarks>
    /// Only the stock history of entity-tracked items is left in <c>article_item_events</c>; it counts no stock and
    /// is not moved.
    /// </remarks>
    public static void DeleteArticleItemEventData(this MigrationBuilder migrationBuilder)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);

        // Deleting the base rows cascades to article_item_events.
        migrationBuilder.Sql("DELETE FROM events WHERE event_type = 0;");

        migrationBuilder.Sql("DELETE FROM settings WHERE scope = 0;");

        migrationBuilder.Sql("DELETE FROM actor_permissions WHERE action_type = 19;");

        migrationBuilder.Sql("DELETE FROM user_group_permissions WHERE action_type = 19;");
    }

    /// <summary>
    /// Renames the compaction table and its constraints, keeping the stock history horizon of every article.
    /// </summary>
    public static void RenameCompactionTable(this MigrationBuilder migrationBuilder, string from, string to)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);

        migrationBuilder.Sql($"ALTER TABLE {from} RENAME TO {to};");

        migrationBuilder.Sql($"ALTER TABLE {to} RENAME CONSTRAINT pk_{from} TO pk_{to};");

        migrationBuilder.Sql($"ALTER TABLE {to} RENAME CONSTRAINT fk_{from}_articles_article_guid TO fk_{to}_articles_article_guid;");

        migrationBuilder.Sql($"ALTER INDEX ix_{from}_article_guid RENAME TO ix_{to}_article_guid;");
    }

    /// <summary>
    /// Puts back the triggers of a recreated <c>article_item_events</c>, which earlier migrations rename and drop on
    /// their way down. Their functions are not dropped with the table.
    /// </summary>
    public static void CreateArticleItemEventTriggers(this MigrationBuilder migrationBuilder)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);

        migrationBuilder.Sql(
            """
            CREATE TRIGGER tr_article_item_events_delete_base_row
            AFTER DELETE ON article_item_events
            FOR EACH ROW EXECUTE FUNCTION fn_item_events_delete_base_row();
            """);

        migrationBuilder.Sql(
            """
            CREATE TRIGGER tr_item_container_metrics_mark_item_events
            AFTER INSERT OR DELETE ON article_item_events
            FOR EACH ROW EXECUTE FUNCTION fn_item_container_metrics_mark_item_events();
            """);
    }
}
