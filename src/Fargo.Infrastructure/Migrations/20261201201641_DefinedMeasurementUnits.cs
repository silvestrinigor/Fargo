using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Fargo.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class DefinedMeasurementUnits : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<short>(
                name: "mass_unit",
                table: "articles",
                type: "smallint",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "mass_value",
                table: "articles",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<short>(
                name: "x_unit",
                table: "article_dimensions",
                type: "smallint",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "x_value",
                table: "article_dimensions",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<short>(
                name: "y_unit",
                table: "article_dimensions",
                type: "smallint",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "y_value",
                table: "article_dimensions",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<short>(
                name: "z_unit",
                table: "article_dimensions",
                type: "smallint",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "z_value",
                table: "article_dimensions",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<short>(
                name: "max_mass_unit",
                table: "article_containers",
                type: "smallint",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "max_mass_value",
                table: "article_containers",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "mass_in_grams",
                table: "articles",
                type: "double precision",
                nullable: true,
                computedColumnSql: "CASE mass_unit WHEN 1 THEN mass_value * 0.001 WHEN 2 THEN mass_value * 1 WHEN 3 THEN mass_value * 1000 WHEN 4 THEN mass_value * 1000000 WHEN 5 THEN mass_value * 28.349523125 WHEN 6 THEN mass_value * 453.59237 END",
                stored: true);

            migrationBuilder.AddColumn<double>(
                name: "x_in_millimeters",
                table: "article_dimensions",
                type: "double precision",
                nullable: true,
                computedColumnSql: "CASE x_unit WHEN 1 THEN x_value * 1 WHEN 2 THEN x_value * 10 WHEN 3 THEN x_value * 1000 WHEN 4 THEN x_value * 25.4 WHEN 5 THEN x_value * 304.8 END",
                stored: true);

            migrationBuilder.AddColumn<double>(
                name: "y_in_millimeters",
                table: "article_dimensions",
                type: "double precision",
                nullable: true,
                computedColumnSql: "CASE y_unit WHEN 1 THEN y_value * 1 WHEN 2 THEN y_value * 10 WHEN 3 THEN y_value * 1000 WHEN 4 THEN y_value * 25.4 WHEN 5 THEN y_value * 304.8 END",
                stored: true);

            migrationBuilder.AddColumn<double>(
                name: "z_in_millimeters",
                table: "article_dimensions",
                type: "double precision",
                nullable: true,
                computedColumnSql: "CASE z_unit WHEN 1 THEN z_value * 1 WHEN 2 THEN z_value * 10 WHEN 3 THEN z_value * 1000 WHEN 4 THEN z_value * 25.4 WHEN 5 THEN z_value * 304.8 END",
                stored: true);

            migrationBuilder.AddColumn<double>(
                name: "max_mass_in_grams",
                table: "article_containers",
                type: "double precision",
                nullable: true,
                computedColumnSql: "CASE max_mass_unit WHEN 1 THEN max_mass_value * 0.001 WHEN 2 THEN max_mass_value * 1 WHEN 3 THEN max_mass_value * 1000 WHEN 4 THEN max_mass_value * 1000000 WHEN 5 THEN max_mass_value * 28.349523125 WHEN 6 THEN max_mass_value * 453.59237 END",
                stored: true);

            migrationBuilder.CreateTable(
                name: "unit_length_types",
                columns: table => new
                {
                    id = table.Column<short>(type: "smallint", nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_unit_length_types", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "unit_mass_types",
                columns: table => new
                {
                    id = table.Column<short>(type: "smallint", nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_unit_mass_types", x => x.id);
                });

            migrationBuilder.InsertData(
                table: "unit_length_types",
                columns: new[] { "id", "name" },
                values: new object[,]
                {
                    { (short)1, "Millimeter" },
                    { (short)2, "Centimeter" },
                    { (short)3, "Meter" },
                    { (short)4, "Inch" },
                    { (short)5, "Foot" }
                });

            migrationBuilder.InsertData(
                table: "unit_mass_types",
                columns: new[] { "id", "name" },
                values: new object[,]
                {
                    { (short)1, "Milligram" },
                    { (short)2, "Gram" },
                    { (short)3, "Kilogram" },
                    { (short)4, "Tonne" },
                    { (short)5, "Ounce" },
                    { (short)6, "Pound" }
                });

            // Copy the stored measurements before the old jsonb columns go. Every stored unit must be one of the
            // defined ones; otherwise the migration stops and lists them, so nothing is lost silently.
            migrationBuilder.Sql(@"
                DO $$
                DECLARE unsupported text;
                BEGIN
                    SELECT string_agg(DISTINCT format('%s.%s: %s', source, field, unit), ', ')
                    INTO unsupported
                    FROM (
                        SELECT 'articles' AS source, 'mass' AS field, mass->>'unit' AS unit, 'mass' AS kind FROM articles WHERE mass IS NOT NULL
                        UNION ALL SELECT 'article_containers', 'max_mass', max_mass->>'unit', 'mass' FROM article_containers WHERE max_mass IS NOT NULL
                        UNION ALL SELECT 'article_dimensions', 'x', x->>'unit', 'length' FROM article_dimensions WHERE x IS NOT NULL
                        UNION ALL SELECT 'article_dimensions', 'y', y->>'unit', 'length' FROM article_dimensions WHERE y IS NOT NULL
                        UNION ALL SELECT 'article_dimensions', 'z', z->>'unit', 'length' FROM article_dimensions WHERE z IS NOT NULL
                    ) AS stored
                    WHERE (kind = 'mass' AND lower(unit) NOT IN ('mg', 'g', 'kg', 't', 'oz', 'lb'))
                       OR (kind = 'length' AND lower(unit) NOT IN ('mm', 'cm', 'm', 'in', 'ft'))
                       OR unit IS NULL;

                    IF unsupported IS NOT NULL THEN
                        RAISE EXCEPTION 'Stored measurements use units that are not supported: %. Convert them to mg, g, kg, t, oz, lb (mass) or mm, cm, m, in, ft (length) and run the migration again.', unsupported;
                    END IF;
                END $$;

                UPDATE articles
                SET mass_value = (mass->>'value')::double precision,
                    mass_unit = CASE lower(mass->>'unit')
                        WHEN 'mg' THEN 1 WHEN 'g' THEN 2 WHEN 'kg' THEN 3 WHEN 't' THEN 4 WHEN 'oz' THEN 5 WHEN 'lb' THEN 6 END
                WHERE mass IS NOT NULL;

                UPDATE article_containers
                SET max_mass_value = (max_mass->>'value')::double precision,
                    max_mass_unit = CASE lower(max_mass->>'unit')
                        WHEN 'mg' THEN 1 WHEN 'g' THEN 2 WHEN 'kg' THEN 3 WHEN 't' THEN 4 WHEN 'oz' THEN 5 WHEN 'lb' THEN 6 END
                WHERE max_mass IS NOT NULL;

                UPDATE article_dimensions
                SET x_value = (x->>'value')::double precision,
                    x_unit = CASE lower(x->>'unit') WHEN 'mm' THEN 1 WHEN 'cm' THEN 2 WHEN 'm' THEN 3 WHEN 'in' THEN 4 WHEN 'ft' THEN 5 END,
                    y_value = (y->>'value')::double precision,
                    y_unit = CASE lower(y->>'unit') WHEN 'mm' THEN 1 WHEN 'cm' THEN 2 WHEN 'm' THEN 3 WHEN 'in' THEN 4 WHEN 'ft' THEN 5 END,
                    z_value = (z->>'value')::double precision,
                    z_unit = CASE lower(z->>'unit') WHEN 'mm' THEN 1 WHEN 'cm' THEN 2 WHEN 'm' THEN 3 WHEN 'in' THEN 4 WHEN 'ft' THEN 5 END;
            ");
            migrationBuilder.DropColumn(
                name: "mass",
                table: "articles");

            migrationBuilder.DropColumn(
                name: "x",
                table: "article_dimensions");

            migrationBuilder.DropColumn(
                name: "y",
                table: "article_dimensions");

            migrationBuilder.DropColumn(
                name: "z",
                table: "article_dimensions");

            migrationBuilder.DropColumn(
                name: "max_mass",
                table: "article_containers");

            migrationBuilder.CreateIndex(
                name: "ix_articles_mass_unit",
                table: "articles",
                column: "mass_unit");

            migrationBuilder.AddCheckConstraint(
                name: "ck_articles_mass_value_and_unit",
                table: "articles",
                sql: "(mass_value IS NULL) = (mass_unit IS NULL)");

            migrationBuilder.CreateIndex(
                name: "ix_article_dimensions_x_unit",
                table: "article_dimensions",
                column: "x_unit");

            migrationBuilder.CreateIndex(
                name: "ix_article_dimensions_y_unit",
                table: "article_dimensions",
                column: "y_unit");

            migrationBuilder.CreateIndex(
                name: "ix_article_dimensions_z_unit",
                table: "article_dimensions",
                column: "z_unit");

            migrationBuilder.AddCheckConstraint(
                name: "ck_article_dimensions_x_value_and_unit",
                table: "article_dimensions",
                sql: "(x_value IS NULL) = (x_unit IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_article_dimensions_y_value_and_unit",
                table: "article_dimensions",
                sql: "(y_value IS NULL) = (y_unit IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_article_dimensions_z_value_and_unit",
                table: "article_dimensions",
                sql: "(z_value IS NULL) = (z_unit IS NULL)");

            migrationBuilder.CreateIndex(
                name: "ix_article_containers_max_mass_unit",
                table: "article_containers",
                column: "max_mass_unit");

            migrationBuilder.AddCheckConstraint(
                name: "ck_article_containers_max_mass_value_and_unit",
                table: "article_containers",
                sql: "(max_mass_value IS NULL) = (max_mass_unit IS NULL)");

            migrationBuilder.CreateIndex(
                name: "ix_unit_length_types_name",
                table: "unit_length_types",
                column: "name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_unit_mass_types_name",
                table: "unit_mass_types",
                column: "name",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "fk_article_containers_unit_mass_types_max_mass_unit",
                table: "article_containers",
                column: "max_mass_unit",
                principalTable: "unit_mass_types",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_article_dimensions_unit_length_types_x_unit",
                table: "article_dimensions",
                column: "x_unit",
                principalTable: "unit_length_types",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_article_dimensions_unit_length_types_y_unit",
                table: "article_dimensions",
                column: "y_unit",
                principalTable: "unit_length_types",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_article_dimensions_unit_length_types_z_unit",
                table: "article_dimensions",
                column: "z_unit",
                principalTable: "unit_length_types",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_articles_unit_mass_types_mass_unit",
                table: "articles",
                column: "mass_unit",
                principalTable: "unit_mass_types",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "mass",
                table: "articles",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "x",
                table: "article_dimensions",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "y",
                table: "article_dimensions",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "z",
                table: "article_dimensions",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "max_mass",
                table: "article_containers",
                type: "jsonb",
                nullable: true);

            // Copy the measurements back to the jsonb columns, with the abbreviations the old converters wrote.
            migrationBuilder.Sql(@"
                UPDATE articles
                SET mass = jsonb_build_object('value', mass_value, 'unit',
                    CASE mass_unit WHEN 1 THEN 'mg' WHEN 2 THEN 'g' WHEN 3 THEN 'kg' WHEN 4 THEN 't' WHEN 5 THEN 'oz' WHEN 6 THEN 'lb' END)
                WHERE mass_value IS NOT NULL;

                UPDATE article_containers
                SET max_mass = jsonb_build_object('value', max_mass_value, 'unit',
                    CASE max_mass_unit WHEN 1 THEN 'mg' WHEN 2 THEN 'g' WHEN 3 THEN 'kg' WHEN 4 THEN 't' WHEN 5 THEN 'oz' WHEN 6 THEN 'lb' END)
                WHERE max_mass_value IS NOT NULL;

                UPDATE article_dimensions
                SET x = CASE WHEN x_value IS NULL THEN NULL ELSE jsonb_build_object('value', x_value, 'unit',
                        CASE x_unit WHEN 1 THEN 'mm' WHEN 2 THEN 'cm' WHEN 3 THEN 'm' WHEN 4 THEN 'in' WHEN 5 THEN 'ft' END) END,
                    y = CASE WHEN y_value IS NULL THEN NULL ELSE jsonb_build_object('value', y_value, 'unit',
                        CASE y_unit WHEN 1 THEN 'mm' WHEN 2 THEN 'cm' WHEN 3 THEN 'm' WHEN 4 THEN 'in' WHEN 5 THEN 'ft' END) END,
                    z = CASE WHEN z_value IS NULL THEN NULL ELSE jsonb_build_object('value', z_value, 'unit',
                        CASE z_unit WHEN 1 THEN 'mm' WHEN 2 THEN 'cm' WHEN 3 THEN 'm' WHEN 4 THEN 'in' WHEN 5 THEN 'ft' END) END;
            ");

            migrationBuilder.DropForeignKey(
                name: "fk_article_containers_unit_mass_types_max_mass_unit",
                table: "article_containers");

            migrationBuilder.DropForeignKey(
                name: "fk_article_dimensions_unit_length_types_x_unit",
                table: "article_dimensions");

            migrationBuilder.DropForeignKey(
                name: "fk_article_dimensions_unit_length_types_y_unit",
                table: "article_dimensions");

            migrationBuilder.DropForeignKey(
                name: "fk_article_dimensions_unit_length_types_z_unit",
                table: "article_dimensions");

            migrationBuilder.DropForeignKey(
                name: "fk_articles_unit_mass_types_mass_unit",
                table: "articles");

            migrationBuilder.DropTable(
                name: "unit_length_types");

            migrationBuilder.DropTable(
                name: "unit_mass_types");

            migrationBuilder.DropIndex(
                name: "ix_articles_mass_unit",
                table: "articles");

            migrationBuilder.DropCheckConstraint(
                name: "ck_articles_mass_value_and_unit",
                table: "articles");

            migrationBuilder.DropIndex(
                name: "ix_article_dimensions_x_unit",
                table: "article_dimensions");

            migrationBuilder.DropIndex(
                name: "ix_article_dimensions_y_unit",
                table: "article_dimensions");

            migrationBuilder.DropIndex(
                name: "ix_article_dimensions_z_unit",
                table: "article_dimensions");

            migrationBuilder.DropCheckConstraint(
                name: "ck_article_dimensions_x_value_and_unit",
                table: "article_dimensions");

            migrationBuilder.DropCheckConstraint(
                name: "ck_article_dimensions_y_value_and_unit",
                table: "article_dimensions");

            migrationBuilder.DropCheckConstraint(
                name: "ck_article_dimensions_z_value_and_unit",
                table: "article_dimensions");

            migrationBuilder.DropIndex(
                name: "ix_article_containers_max_mass_unit",
                table: "article_containers");

            migrationBuilder.DropCheckConstraint(
                name: "ck_article_containers_max_mass_value_and_unit",
                table: "article_containers");

            migrationBuilder.DropColumn(
                name: "mass_in_grams",
                table: "articles");

            migrationBuilder.DropColumn(
                name: "x_in_millimeters",
                table: "article_dimensions");

            migrationBuilder.DropColumn(
                name: "y_in_millimeters",
                table: "article_dimensions");

            migrationBuilder.DropColumn(
                name: "z_in_millimeters",
                table: "article_dimensions");

            migrationBuilder.DropColumn(
                name: "max_mass_in_grams",
                table: "article_containers");

            migrationBuilder.DropColumn(
                name: "mass_unit",
                table: "articles");

            migrationBuilder.DropColumn(
                name: "mass_value",
                table: "articles");

            migrationBuilder.DropColumn(
                name: "x_unit",
                table: "article_dimensions");

            migrationBuilder.DropColumn(
                name: "x_value",
                table: "article_dimensions");

            migrationBuilder.DropColumn(
                name: "y_unit",
                table: "article_dimensions");

            migrationBuilder.DropColumn(
                name: "y_value",
                table: "article_dimensions");

            migrationBuilder.DropColumn(
                name: "z_unit",
                table: "article_dimensions");

            migrationBuilder.DropColumn(
                name: "z_value",
                table: "article_dimensions");

            migrationBuilder.DropColumn(
                name: "max_mass_unit",
                table: "article_containers");

            migrationBuilder.DropColumn(
                name: "max_mass_value",
                table: "article_containers");

        }
    }
}
