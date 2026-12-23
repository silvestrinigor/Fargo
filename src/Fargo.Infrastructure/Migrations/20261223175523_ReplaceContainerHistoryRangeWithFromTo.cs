using System;
using Microsoft.EntityFrameworkCore.Migrations;
using NpgsqlTypes;

#nullable disable

namespace Fargo.Infrastructure.Migrations
{
    /// <summary>
    /// Replaces the <c>tstzrange</c> + GiST exclusion design of <c>item_parent_container_history</c> with two
    /// plain columns (<c>valid_from</c>, open-ended <c>valid_to</c>) and b-tree indexes, so moving or restatusing
    /// an item no longer maintains two GiST indexes. The maintenance trigger is kept (now in from/to form) and
    /// non-overlap stays guaranteed by its close-then-open, without the exclusion constraint.
    /// </summary>
    /// <inheritdoc />
    public partial class ReplaceContainerHistoryRangeWithFromTo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Drop the objects that depend on valid_period: the GiST read index, and the range trigger with its
            // function and the GiST exclusion constraint (DropItemParentContainerHistoryTrigger drops all three).
            migrationBuilder.DropItemParentContainerHistoryParentPeriodIndex();
            migrationBuilder.DropItemParentContainerHistoryTrigger();

            // The plain foreign-key indexes are superseded by the composite (…, valid_from) indexes below.
            migrationBuilder.DropIndex(
                name: "ix_item_parent_container_history_item_guid",
                table: "item_parent_container_history");

            migrationBuilder.DropIndex(
                name: "ix_item_parent_container_history_parent_item_container_guid",
                table: "item_parent_container_history");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "valid_from",
                table: "item_parent_container_history",
                type: "timestamp with time zone",
                nullable: false,
                defaultValueSql: "now()");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "valid_to",
                table: "item_parent_container_history",
                type: "timestamp with time zone",
                nullable: true);

            // Carry the existing periods across: the lower bound is the start, an infinite upper bound is an open
            // (null) end, a finite one is the end instant.
            migrationBuilder.Sql(
                """
                UPDATE item_parent_container_history
                SET valid_from = lower(valid_period),
                    valid_to = CASE WHEN upper_inf(valid_period) THEN NULL ELSE upper(valid_period) END;
                """);

            migrationBuilder.DropColumn(
                name: "valid_period",
                table: "item_parent_container_history");

            migrationBuilder.CreateIndex(
                name: "ix_item_parent_container_history_item_guid_valid_from",
                table: "item_parent_container_history",
                columns: new[] { "item_guid", "valid_from" });

            migrationBuilder.CreateIndex(
                name: "ix_item_parent_container_history_parent_item_container_guid_va",
                table: "item_parent_container_history",
                columns: new[] { "parent_item_container_guid", "valid_from" });

            migrationBuilder.CreateItemParentContainerHistoryFromToTrigger();
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropItemParentContainerHistoryFromToTrigger();

            migrationBuilder.DropIndex(
                name: "ix_item_parent_container_history_item_guid_valid_from",
                table: "item_parent_container_history");

            migrationBuilder.DropIndex(
                name: "ix_item_parent_container_history_parent_item_container_guid_va",
                table: "item_parent_container_history");

            migrationBuilder.AddColumn<NpgsqlRange<DateTimeOffset>>(
                name: "valid_period",
                table: "item_parent_container_history",
                type: "tstzrange",
                nullable: false,
                defaultValueSql: "tstzrange(now(), 'infinity', '[)')");

            // Rebuild the range from the two columns: an open (null) end becomes an infinite upper bound.
            migrationBuilder.Sql(
                """
                UPDATE item_parent_container_history
                SET valid_period = tstzrange(valid_from, COALESCE(valid_to, 'infinity'::timestamptz), '[)');
                """);

            migrationBuilder.DropColumn(
                name: "valid_from",
                table: "item_parent_container_history");

            migrationBuilder.DropColumn(
                name: "valid_to",
                table: "item_parent_container_history");

            migrationBuilder.CreateIndex(
                name: "ix_item_parent_container_history_item_guid",
                table: "item_parent_container_history",
                column: "item_guid");

            migrationBuilder.CreateIndex(
                name: "ix_item_parent_container_history_parent_item_container_guid",
                table: "item_parent_container_history",
                column: "parent_item_container_guid");

            // Restore the GiST exclusion constraint and the status-aware range trigger (the state before this
            // migration), then the GiST read index.
            migrationBuilder.Sql("CREATE EXTENSION IF NOT EXISTS btree_gist;");

            migrationBuilder.Sql(
                """
                ALTER TABLE item_parent_container_history
                    ADD CONSTRAINT ex_item_parent_container_history_no_overlap
                    EXCLUDE USING gist (item_guid WITH =, valid_period WITH &&);
                """);

            migrationBuilder.Sql(
                """
                CREATE OR REPLACE FUNCTION fn_item_parent_container_history()
                RETURNS TRIGGER
                LANGUAGE plpgsql
                AS $$
                DECLARE
                    change_instant timestamptz := clock_timestamp();
                BEGIN
                    IF (TG_OP = 'INSERT') THEN
                        INSERT INTO item_parent_container_history
                            (item_guid, parent_item_container_guid, removed_from_containers, status, valid_period)
                        VALUES
                            (NEW.guid,
                             NEW.parent_item_container_guid,
                             NEW.parent_item_container_guid IS NULL,
                             NEW.status,
                             tstzrange(change_instant, 'infinity', '[)'));

                        RETURN NEW;
                    END IF;

                    IF (TG_OP = 'UPDATE') THEN
                        IF (NEW.parent_item_container_guid IS DISTINCT FROM OLD.parent_item_container_guid
                            OR NEW.status IS DISTINCT FROM OLD.status) THEN
                            UPDATE item_parent_container_history
                            SET valid_period = tstzrange(lower(valid_period), change_instant, '[)')
                            WHERE item_guid = NEW.guid
                              AND upper(valid_period) = 'infinity';

                            INSERT INTO item_parent_container_history
                                (item_guid, parent_item_container_guid, removed_from_containers, status, valid_period)
                            VALUES
                                (NEW.guid,
                                 NEW.parent_item_container_guid,
                                 NEW.parent_item_container_guid IS NULL,
                                 NEW.status,
                                 tstzrange(change_instant, 'infinity', '[)'));
                        END IF;

                        RETURN NEW;
                    END IF;

                    RETURN NEW;
                END;
                $$;
                """);

            migrationBuilder.Sql(
                """
                CREATE TRIGGER tr_item_parent_container_history
                AFTER INSERT OR UPDATE OF parent_item_container_guid, status ON items
                FOR EACH ROW
                EXECUTE FUNCTION fn_item_parent_container_history();
                """);

            migrationBuilder.CreateItemParentContainerHistoryParentPeriodIndex();
        }
    }
}
