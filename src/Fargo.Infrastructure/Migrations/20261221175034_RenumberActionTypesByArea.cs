using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fargo.Infrastructure.Migrations
{
    /// <summary>
    /// Renumbers <c>ActionType</c> into a hundred-wide band per area, preserving the permissions already granted.
    /// </summary>
    /// <remarks>
    /// The scaffolded delete/insert of the <c>action_types</c> seed would orphan the stored grants, so the data is
    /// remapped by hand instead: the foreign keys are dropped, every stored code is shifted into a temporary range
    /// disjoint from both the old and the new numbering (so no remap step collides with a primary key), each code is
    /// remapped old-to-new, and the foreign keys are put back. The <c>action_types</c> rows carry their name with
    /// them, so each name ends up on its new id.
    /// </remarks>
    public partial class RenumberActionTypesByArea : Migration
    {
        // Old code -> new code. Value 19 was never assigned, so it has no row to remap.
        private static readonly (int Old, int New)[] Map =
        [
            (1, 1), (2, 3), (3, 2), (4, 101), (5, 103), (6, 102),
            (7, 201), (8, 203), (9, 202), (10, 205),
            (11, 301), (12, 303), (13, 302), (14, 305),
            (15, 601), (16, 603), (17, 602), (18, 801),
            (20, 401), (21, 403), (22, 402), (23, 408),
            (24, 501), (25, 502), (26, 503), (27, 504), (28, 505), (29, 506), (30, 507),
            (31, 204), (32, 304), (33, 404), (34, 104),
            (35, 206), (36, 306), (37, 406), (38, 207), (39, 307), (40, 407),
            (41, 308), (42, 604), (43, 405), (44, 5), (45, 107), (46, 4),
            (47, 7), (48, 6), (49, 108), (50, 208), (51, 309), (52, 605),
            (53, 209), (54, 310), (55, 409), (56, 606), (57, 701), (58, 702),
            (59, 109), (60, 105), (61, 8), (62, 106),
        ];

        private const int TempOffset = 1000;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder) => Remap(migrationBuilder, toNew: true);

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) => Remap(migrationBuilder, toNew: false);

        private static void Remap(MigrationBuilder migrationBuilder, bool toNew)
        {
            migrationBuilder.Sql("ALTER TABLE actor_permissions DROP CONSTRAINT fk_actor_permissions_action_types_action_type;");
            migrationBuilder.Sql("ALTER TABLE user_group_permissions DROP CONSTRAINT fk_user_group_permissions_action_types_action_type;");

            migrationBuilder.Sql("UPDATE action_types SET id = id + " + TempOffset + ";");
            migrationBuilder.Sql("UPDATE actor_permissions SET action_type = action_type + " + TempOffset + ";");
            migrationBuilder.Sql("UPDATE user_group_permissions SET action_type = action_type + " + TempOffset + ";");

            migrationBuilder.Sql("UPDATE action_types SET id = " + CaseExpression("id", toNew) + ";");
            migrationBuilder.Sql("UPDATE actor_permissions SET action_type = " + CaseExpression("action_type", toNew) + ";");
            migrationBuilder.Sql("UPDATE user_group_permissions SET action_type = " + CaseExpression("action_type", toNew) + ";");

            migrationBuilder.Sql(
                "ALTER TABLE actor_permissions ADD CONSTRAINT fk_actor_permissions_action_types_action_type " +
                "FOREIGN KEY (action_type) REFERENCES action_types (id) ON DELETE RESTRICT;");
            migrationBuilder.Sql(
                "ALTER TABLE user_group_permissions ADD CONSTRAINT fk_user_group_permissions_action_types_action_type " +
                "FOREIGN KEY (action_type) REFERENCES action_types (id) ON DELETE RESTRICT;");
        }

        // Maps the temporary value (source + TempOffset) to its counterpart in the other numbering.
        private static string CaseExpression(string column, bool toNew)
        {
            var builder = new System.Text.StringBuilder();

            builder.Append("CASE ").Append(column);

            foreach (var (oldCode, newCode) in Map)
            {
                var source = (toNew ? oldCode : newCode) + TempOffset;
                var target = toNew ? newCode : oldCode;

                builder.Append(" WHEN ").Append(source).Append(" THEN ").Append(target);
            }

            builder.Append(" END");

            return builder.ToString();
        }
    }
}
