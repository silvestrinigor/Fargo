# 22 Defined mass and length unit types

Originals: `defined_mass_unit_types.txt`, `defined_length_unit_types.txt`. Verdict: valid. Merged, same design.
Do it before any capacity math (plans 24 to 27).

## Current state

- `Mass` and `Length` come from UnitsNet in Core (`Article.Mass`, `ArticleDimension.X/Y/Z`,
  `ArticleContainer.MaxMass`) and in DTOs, commands, JSON converters (`Fargo.Api/JsonConverters`).
- Persistence: `MassJsonConverter`/`LengthJsonConverter` store `{ "value": 2.5, "unit": "kg" }` as jsonb with the unit
  the caller used. Units are free abbreviations. Summing or comparing in SQL needs a conversion.
- Request and database depend on UnitsNet shapes. The task wants a defined list, two columns, no UnitsNet in the
  request or database, UnitsNet still usable in code.

## Design

- Enums owned by Fargo: `MassUnit { Milligram=1, Gram=2, Kilogram=3, Tonne=4, Ounce=5, Pound=6 }` and
  `LengthUnit { Millimeter=1, Centimeter=2, Meter=3, Inch=4, Foot=5 }`. Keep the list short, since enum values are
  append-only (confirm the units you need before merging). Lookup tables `unit_mass_types` and `unit_length_types` through `EnumLookup`, as the task
  names them. Expose with `MetadataCatalog.MassUnitTypes` / `LengthUnitTypes` (`GET /metadata/...`).
- Value objects in Core: `MassQuantity(double Value, MassUnit Unit)` and `LengthQuantity(...)` with `ToUnitsNet()`
  and `FromUnitsNet()` helpers (`Fargo.Core` may keep the UnitsNet reference). Domain logic (density, volume) converts
  to UnitsNet internally. Validation: finite, > 0 where required, unit defined (`Enum.IsDefined`).
- Database: replace each jsonb column with two columns, `<name>_value double precision` and `<name>_unit smallint`
  FK to the lookup table. Affected columns: article mass, three dimension axes, container max mass. Also
  consider `ArticleKitComponent`/supply order quantities: those are `Scalar`, not units, leave them.
- Base-unit column for queries: add generated columns `mass_in_grams` and `length_in_millimeters`
  (`GENERATED ALWAYS AS (value * factor(unit)) STORED`, factor via a `CASE`). Plan 25 relies on `mass_in_grams`.
  Index it only if plan 25 needs it.

## Steps

1. Core: enums, quantity value objects, adapt `Article.SetMass`, `ArticleDimension.SetDimensions`,
   `ArticleContainer.SetMaxMass`. Keep behavior (reject zero/negative).
2. Application: DTOs and commands use `MassQuantity`/`LengthQuantity` records:
   `{ "value": 2.5, "unit": 3 }` (numeric enum, like other enums in the API, or string names; follow the existing
   enum JSON convention and check `FargoOpenApiSchemaTransformers`). Remove the UnitsNet JSON converters from the API.
3. Infrastructure: new value converters/owned types (`OwnedNavigation` with `ComplexProperty`, EF 8+), delete the two
   JSON converters, migration with data copy:
   parse the old jsonb, map the abbreviation to the new enum (`g`, `kg`, `mg`, `t`, `oz`, `lb`, `mm`, `cm`, `m`, `in`, `ft`),
   fail the migration loudly on an unknown abbreviation after listing it. Back up first.
4. Clients: regenerate; CLI options like `--mass 2.5kg` keep working through a parser to `MassQuantity`; the CLI/MCP
   help lists the allowed units from the catalog.
5. Docs: `docs/concepts/articles-and-items.md`, REST reference (`unit` becomes an enum), CLI reference.

## Tests

- Round trip every unit; unknown or zero rejected; conversion factors equal UnitsNet for each pair.
- Migration test with rows in each legacy unit.
- JSON contract test for requests.

## Depends on

Nothing, but it is a breaking API change. Blocks plans 24, 25, 26, 27.
