# Analysis: unit values as `"1 kg"` instead of `{ "value": 1, "unit": "kg" }`

Task: `unit_values_possible_api_model_change.txt`. Analysis only. No code changes.

## Outcome

Decided and implemented on the REST API: requests and responses use `"2.5 kg"` for mass, length and volume. The exponent is kept in the output (option A below), written without a plus sign (`1E17`). The audit metadata is unchanged. The sections below are the analysis that led to the decision; where the implementation differs, it says so.

## Conclusion

The change is feasible and I recommend it for mass, length and volume, as one change set on `/v1`. It removes two
duplicated client-side parsers and 20 generated wrapper models, and it matches how the CLI and the MCP tools already take
these values. The price is that API clients now parse a string, and every request and response that carries a measurement
changes. Decide the three points in "Decisions" first.

## Where measurements are used today

| Type | Fields |
| --- | --- |
| Mass | article `mass` (create for all five article types, update, response), container `maxMass`, inventory `activeMass` and `lostMass`, container usage (used, maximum, lost) |
| Length | article `dimension.lengthX`, `lengthY`, `lengthZ` (create, update, response) |
| Volume | container `maxVolume`, inventory `activeVolume` and `lostVolume`, container usage |
| Scalar (quantity) | already a number, or a string such as `"6 box"` when it has a unit. Out of scope. |
| Density | has a JSON converter but no DTO field uses it. Out of scope. |

Today one converter (`MeasurementJsonConverter`) reads and writes the object form. The OpenAPI schema is built in
`OpenApiSchemaTransformers`. In the generated client, every use of a measurement is its own wrapper class
(`ArticleCreateDto_mass`, `ArticleUpdateDto_mass`, ...): 20 files.

Two parsers already read the compact form `2.5kg`: the CLI (`MeasureParser`) and the MCP tools
(`ToolInput.ParseMeasure`). Both split the token and then build the `{ value, unit }` object. The
CLI scan accepts `,` but the number parse (invariant culture, no thousands separator) then rejects `2,5kg`. It also
splits `1e3kg` wrongly, because `e` is not treated as part of the number.

## Proposed format

- **Output (canonical):** `"<number> <unit>"`, with the unit in the spelling the API writes today (`mg g kg t oz lb`,
  `mm cm m in ft`, `mm3 cm3 m3 in3 ft3`) and the number as the shortest invariant-culture text that round-trips the
  double. The unit the value was stored with is kept, as today.
- **Input:** a number, an optional space, and a unit, for example `2.5kg`, `2.5 kg`, `-1e3 g`. The unit is accepted in any
  case, as today. A leading sign, a decimal point and an exponent are allowed. A missing number, a missing unit, `NaN`,
  `Infinity`, a thousands separator or a decimal comma is rejected with a 400 that names the type and lists the units,
  like today's messages.
- **OpenAPI:** `type: string` with a description (units, any case, optional space) and an `example` per type. There is no `pattern`: the units are accepted in any case, which a JSON Schema pattern cannot say. The inlined length object becomes one `Length` schema.
- **Generated client:** the 20 wrapper models disappear and each field becomes `string?`.

## Gains

- One grammar, parsed once on the server. The CLI and MCP parsers can pass the text through, or keep only a light check
  for a friendlier message. Their parsing differences go away.
- Smaller, easier-to-read payloads, and the format a person or an LLM types.
- No half-valid input such as a `value` without a `unit`.
- A measurement could be used in a query string later (for example a mass filter), which the object form cannot.

## Costs and risks

- **Breaking change** for every client that reads or writes these fields (about a dozen request and response types). It is
  acceptable on `/v1` while the project is in development, but it must be shipped with its clients in the same change set.
- **Clients parse text.** A client that needs the number has to split the string. The typed `value` and `unit` fields go
  away in the generated client, so `Fargo.Client` would need a small hand-written helper (parse and format) to avoid each
  consumer writing its own.
- **Number formatting.** Output must use the invariant culture. The shortest round-trip text can use an exponent
  (`1E-05`), which naive client parsers may not expect. Printing with a fixed number of decimals would avoid the exponent
  but lose precision, so I would keep the exponent and document it.
- **Other places that show a measurement stay as they are**, and should be decided separately: the audit metadata, which
  now stores `{ value, unit }`, and the integration events, which carry numbers in base units (grams, millimeters).
- **No dual format.** Accepting both the object and the string on input would make the schema a `oneOf`, which Kiota turns
  into composed types and makes the generated client worse. Because the project is in development, a clean switch is
  simpler.

## Work needed (my estimate: 1 to 2 days)

1. Server: replace the three registrations with one text converter (read, write, errors), update the OpenAPI
   transformer, and update the XML documentation of the DTOs.
2. Regenerate the Kiota client; add the parse and format helper to `Fargo.Client`.
3. CLI and MCP: send the text and drop the object building. Roughly 30 lines in the CLI and 7 in the MCP tools touch
   measurements. Update their tests (4 matching lines in `Fargo.Cli.Tests`, 7 in `Fargo.Mcp.Tests`).
4. Tests: converter tests for each type (valid forms, case, exponent, rejected forms, round-trip), and an end-to-end
   create-and-read of an article with mass and dimensions.
5. Docs: `docs/web-api/overview.md` and the generated CLI and API references.

## Decisions

1. Do the switch for the REST API request and response. **Decided: yes.**
2. Exponent in the output (lossless) or fixed decimals? **Decided: keep the exponent.** Numbers below 0.0001 or from 1e17 up are written with one, such as `1E-05 kg` and `1E17 kg`; input accepts both forms.
3. The audit metadata keeps `{ value, unit }` for now. **Decided: REST API only.**
