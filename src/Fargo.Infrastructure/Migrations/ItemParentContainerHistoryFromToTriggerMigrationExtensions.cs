using Microsoft.EntityFrameworkCore.Migrations;

namespace Fargo.Infrastructure.Migrations;

/// <summary>
/// Migration helpers for the <c>from/to</c> form of the <c>item_parent_container_history</c> maintenance
/// trigger, which replaced the <c>tstzrange</c> + GiST exclusion design to keep item writes off the GiST
/// index maintenance path.
/// </summary>
/// <remarks>
/// Same behaviour as the original range trigger, but the period is two plain columns: <c>valid_from</c> and
/// an open-ended <c>valid_to</c> (<see langword="null"/> while current). On an item insert it opens the first
/// period; when the parent container or status changes it closes the open period (the one with
/// <c>valid_to IS NULL</c>) at the current instant and opens a new one. Non-overlap holds by construction, so
/// no exclusion constraint is needed. <c>clock_timestamp()</c> (not <c>now()</c>) is used so an insert then an
/// update of the same item in one transaction produce strictly increasing, non-overlapping periods.
/// </remarks>
internal static class ItemParentContainerHistoryFromToTriggerMigrationExtensions
{
    private const string TriggerName = "tr_item_parent_container_history";
    private const string FunctionName = "fn_item_parent_container_history";
    private const string HistoryTable = "item_parent_container_history";
    private const string ItemsTable = "items";

    public static void CreateItemParentContainerHistoryFromToTrigger(this MigrationBuilder migrationBuilder)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);

        migrationBuilder.Sql(
            $"""
            CREATE OR REPLACE FUNCTION {FunctionName}()
            RETURNS TRIGGER
            LANGUAGE plpgsql
            AS $$
            DECLARE
                change_instant timestamptz := clock_timestamp();
            BEGIN
                IF (TG_OP = 'INSERT') THEN
                    INSERT INTO {HistoryTable}
                        (item_guid, parent_item_container_guid, removed_from_containers, status, valid_from, valid_to)
                    VALUES
                        (NEW.guid,
                         NEW.parent_item_container_guid,
                         NEW.parent_item_container_guid IS NULL,
                         NEW.status,
                         change_instant,
                         NULL);

                    RETURN NEW;
                END IF;

                IF (TG_OP = 'UPDATE') THEN
                    IF (NEW.parent_item_container_guid IS DISTINCT FROM OLD.parent_item_container_guid
                        OR NEW.status IS DISTINCT FROM OLD.status) THEN
                        -- Close the currently open period for this item.
                        UPDATE {HistoryTable}
                        SET valid_to = change_instant
                        WHERE item_guid = NEW.guid
                          AND valid_to IS NULL;

                        -- Open the new period reflecting the new parent and status.
                        INSERT INTO {HistoryTable}
                            (item_guid, parent_item_container_guid, removed_from_containers, status, valid_from, valid_to)
                        VALUES
                            (NEW.guid,
                             NEW.parent_item_container_guid,
                             NEW.parent_item_container_guid IS NULL,
                             NEW.status,
                             change_instant,
                             NULL);
                    END IF;

                    RETURN NEW;
                END IF;

                RETURN NEW;
            END;
            $$;
            """);

        migrationBuilder.Sql(
            $"""
            CREATE TRIGGER {TriggerName}
            AFTER INSERT OR UPDATE OF parent_item_container_guid, status ON {ItemsTable}
            FOR EACH ROW
            EXECUTE FUNCTION {FunctionName}();
            """);
    }

    public static void DropItemParentContainerHistoryFromToTrigger(this MigrationBuilder migrationBuilder)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);

        migrationBuilder.Sql($"DROP TRIGGER IF EXISTS {TriggerName} ON {ItemsTable};");
        migrationBuilder.Sql($"DROP FUNCTION IF EXISTS {FunctionName}();");
    }
}
