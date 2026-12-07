using Fargo.Core.Units;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Globalization;
using System.Text;

namespace Fargo.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps a measurement stored in private <c>&lt;name&gt;Value</c> / <c>&lt;name&gt;Unit</c> fields to two columns,
/// <c>&lt;name&gt;_value</c> and <c>&lt;name&gt;_unit</c> (a foreign key to the unit reference table), plus a generated
/// column in the base unit for queries.
/// </summary>
internal static class MeasurementColumns
{
    public static void HasMass<TEntity>(this EntityTypeBuilder<TEntity> builder, string name, string table)
        where TEntity : class
        => builder.HasMeasurement<TEntity, MassUnitType>(
            name, table, "unit_mass_types", "grams",
            MeasurementUnits.Mass.Select(u => ((short)u.Type, u.GramsPerUnit)));

    public static void HasLength<TEntity>(this EntityTypeBuilder<TEntity> builder, string name, string table)
        where TEntity : class
        => builder.HasMeasurement<TEntity, LengthUnitType>(
            name, table, "unit_length_types", "millimeters",
            MeasurementUnits.Length.Select(u => ((short)u.Type, u.MillimetersPerUnit)));

    public static void HasVolume<TEntity>(this EntityTypeBuilder<TEntity> builder, string name, string table)
        where TEntity : class
        => builder.HasMeasurement<TEntity, VolumeUnitType>(
            name, table, "unit_volume_types", "cubicMillimeters",
            MeasurementUnits.Volume.Select(u => ((short)u.Type, u.CubicMillimetersPerUnit)));

    /// <summary>
    /// The SQL of the generated base-unit column: the value times the factor of its unit, from the same table the code
    /// uses.
    /// </summary>
    public static string BaseUnitSql(string column, IEnumerable<(short Unit, double Factor)> factors)
    {
        var sql = new StringBuilder($"CASE {column}_unit");

        foreach (var (unit, factor) in factors)
        {
            sql.Append(CultureInfo.InvariantCulture, $" WHEN {unit} THEN {column}_value * {factor.ToString("R", CultureInfo.InvariantCulture)}");
        }

        return sql.Append(" END").ToString();
    }

    private static void HasMeasurement<TEntity, TUnit>(
        this EntityTypeBuilder<TEntity> builder,
        string name,
        string table,
        string unitTable,
        string baseUnit,
        IEnumerable<(short Unit, double Factor)> factors)
        where TEntity : class
        where TUnit : struct, Enum
    {
        var column = ToSnakeCase(name);

        builder.Property<double?>(name + "Value").HasColumnName(column + "_value");

        builder.Property<TUnit?>(name + "Unit").HasColumnName(column + "_unit");

        // Not written by the code: PostgreSQL computes it from the two columns.
        builder.Property<double?>(char.ToUpperInvariant(name[0]) + name[1..] + "In" + char.ToUpperInvariant(baseUnit[0]) + baseUnit[1..])
            .HasColumnName($"{column}_in_{ToSnakeCase(baseUnit)}")
            .HasComputedColumnSql(BaseUnitSql(column, factors), stored: true);

        builder
        .HasOne<EnumLookup<TUnit>>()
        .WithMany()
        .HasForeignKey(name + "Unit")
        .OnDelete(DeleteBehavior.Restrict)
        .HasConstraintName($"fk_{table}_{unitTable}_{column}_unit");

        // A value always comes with its unit.
        builder.ToTable(t => t.HasCheckConstraint(
            $"ck_{table}_{column}_value_and_unit",
            $"({column}_value IS NULL) = ({column}_unit IS NULL)"));
    }

    private static string ToSnakeCase(string name)
    {
        var builder = new StringBuilder();

        foreach (var c in name)
        {
            if (char.IsUpper(c) && builder.Length > 0)
            {
                builder.Append('_');
            }

            builder.Append(char.ToLowerInvariant(c));
        }

        return builder.ToString();
    }
}
