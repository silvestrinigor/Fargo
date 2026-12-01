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

## Decision: units are strings in the API, numbers only in the database

Decided: the API keeps sending and receiving unit **abbreviations as strings**, in requests and in responses, as it
does today:

```json
{ "mass": { "value": 2.5, "unit": "kg" } }
```

The numeric enum is used only in the database (the `<name>_unit smallint` column and its lookup table) and in code. It
does not appear in any request or response, CLI output or MCP result for now. What changes for clients is that only the
defined units are accepted, and responses always use the one canonical abbreviation of each unit.

## Design

- Enums owned by Fargo, each member with one canonical abbreviation:

  | `MassUnit` | Abbreviation | `LengthUnit` | Abbreviation |
  | --- | --- | --- | --- |
  | `Milligram = 1` | `mg` | `Millimeter = 1` | `mm` |
  | `Gram = 2` | `g` | `Centimeter = 2` | `cm` |
  | `Kilogram = 3` | `kg` | `Meter = 3` | `m` |
  | `Tonne = 4` | `t` | `Inch = 4` | `in` |
  | `Ounce = 5` | `oz` | `Foot = 5` | `ft` |
  | `Pound = 6` | `lb` | | |

  Enum values are append-only, so keep the list short and confirm it before merging. The abbreviation map lives in
  Core next to the enums (`MassUnits.Abbreviation(unit)` / `MassUnits.TryParse("kg", out unit)`), so the API, the
  CLI, the MCP and the migration all use the same table.
- Parsing: exact abbreviations from the table, case-insensitive (`KG` is accepted, `kg` is written back). Anything else,
  including other UnitsNet abbreviations such as `µg` or `st`, is rejected with 400 and a message listing the allowed
  units. No numeric unit is accepted in JSON.
- Lookup tables `unit_mass_types` and `unit_length_types` through `EnumLookup`, as the task names them. Their `name`
  column holds the enum name; add an `abbreviation` column so the database can be read without the code.
- Metadata: `GET /metadata/mass-units` and `GET /metadata/length-units` list the allowed units for clients. Because the
  API speaks abbreviations, these entries must show the abbreviation (for example `{ "id": 3, "name": "Kilogram",
  "abbreviation": "kg" }`), not only the id; add the field to the catalog entry only for these two catalogs, or give
  them their own small DTO.
- Value objects in Core: `MassQuantity(double Value, MassUnit Unit)` and `LengthQuantity(...)` with `ToUnitsNet()`
  and `FromUnitsNet()` helpers (`Fargo.Core` may keep the UnitsNet reference). Domain logic (density, volume, plan 24's
  mass sums) converts to UnitsNet internally. Validation: finite, > 0 where required, unit defined (`Enum.IsDefined`).
- Database: replace each jsonb column with two columns, `<name>_value double precision` and `<name>_unit smallint`
  FK to the lookup table. Affected columns: article mass, three dimension axes, container max mass. `Scalar`
  quantities (kit components, supply order lines) have no unit and stay as they are.
- Base-unit column for queries: add generated columns `mass_in_grams` and `length_in_millimeters`
  (`GENERATED ALWAYS AS (value * factor(unit)) STORED`, factor via a `CASE`). Plan 25 relies on `mass_in_grams`, and
  plan 24's in-memory sum can move to SQL with it. Index it only if plan 25 needs it.

## Steps

1. Core: enums, the abbreviation table with `TryParse`/`Abbreviation`, quantity value objects; adapt
   `Article.SetMetrics`, `ArticleDimension`, `ArticleContainer.SetMaxMass`. Keep behavior (reject zero/negative).
2. API: rewrite `Fargo.Api/JsonConverters/MassJsonConverter` and `LengthJsonConverter` to read and write
   `MassQuantity`/`LengthQuantity` through the abbreviation table instead of `UnitParser`. The wire shape stays
   `{ "value": number, "unit": string }`. `DensityJsonConverter` writes a mass per volume: check which units it uses and
   keep it consistent (string abbreviations). In OpenAPI, describe `unit` as a string with an `enum` of the allowed
   abbreviations (`FargoOpenApiSchemaTransformers`), so Kiota clients and the reference show the list.
3. Infrastructure: value converters or complex properties (EF 8+) for the two columns; delete the two jsonb value
   converters in `Persistence/ValueConverters`; migration with data copy: parse the old jsonb, map the abbreviation to
   the new enum with the same table (plus the UnitsNet spellings found in the data, such as `kgs` if any), and fail the
   migration loudly on an unknown abbreviation after listing the offending rows. Back up first.
4. Clients: regenerate. Kiota keeps `unit` a string, so the CLI keeps `--mass 2.5kg` style input and prints
   `2.5 kg`; it validates against the same list and the help shows it (from `fargo metadata mass-units`). MCP tools
   keep taking and returning `unit` as a string and list the allowed values in their descriptions.
5. Docs: `docs/concepts/articles-and-items.md` (the allowed units and that responses use the canonical abbreviation),
   REST reference, CLI reference.

## Tests

- Round trip every unit through JSON: the request abbreviation (any case) comes back canonical.
- Unknown units, numeric units, zero and negative values are rejected with 400.
- Conversion factors equal UnitsNet for each pair.
- The stored row has the numeric unit; no response contains a number for `unit`.
- Migration test with rows in each legacy unit, and one with an unknown unit that fails.
- JSON contract test for requests and responses.

## Depends on

Nothing. The wire shape does not change, but it is still a breaking change for callers that send units outside the
list. Blocks plans 25, 26, 27, and lets plan 24 sum masses in SQL.

## Outcome

Done, with the API keeping unit abbreviations as strings. Differences from the design above:

- The enums are `MassUnitType` and `LengthUnitType` (`Fargo.Core.Units`), to avoid clashing with UnitsNet's
  `MassUnit`/`LengthUnit`. The table is `MeasurementUnits`.
- No `MassQuantity`/`LengthQuantity` value objects: the domain keeps exposing UnitsNet `Mass`/`Length`, backed by
  private value and unit fields that EF maps to the two columns. Setting a unit outside the table throws, so only the
  defined units can be stored. This kept every command, DTO and calculation unchanged.
- The lookup tables have no `abbreviation` column (`EnumLookup` holds id and name only); the abbreviation lives in
  `MeasurementUnits`.
- `GET /v1/metadata/mass-units` and `/length-units` return `{ abbreviation, name }` with no number, since the API
  never uses the numbers. CLI and MCP list the units in their help text; they do not call the catalog.
- OpenAPI describes the allowed units in the `unit` description rather than an `enum`: with `enum` Kiota generated
  one enum type per property, so clients would no longer send a string.
- Plan 24's contents mass now reads the generated `mass_in_grams` column.
- Not verified: `DefinedMeasurementUnitsMigrationTests` needs Postgres.
