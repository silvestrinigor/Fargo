# Plan: prepare Fargo.Web for more languages (web and API)

## Goal

Fargo.Web shows its UI in English only, and the text is written straight into
the components and a few C# classes. Examples:

- labels and messages in `.razor` files;
- help texts in `ArticleHelp` and `ReferenceHelp`;
- type labels in `ArticleLabels`;
- validation messages in `DataAnnotations` attributes.

The goal is to reorganize the app so a new language can be added by
translating resource files, with no code changes. English stays the default
and the only language shipped in this increment.

## Today (audit)

- There are 59 `.razor` and `.cs` files, almost all with English text in
  markup or in C# strings.
- There are about 40 interpolated or formatted strings that build sentences,
  for example `$"{hidden} of {count} {noun} {(hidden == 1 ? "is" : "are")}
  restricted."` and `$"New {type} article"`. They mix English grammar into the
  code, and most other languages need a different word order and different
  plural rules.
- `App.razor` hardcodes `<html lang="en">`.
- There is no request localization, no culture selection and no resource
  files.
- Numbers come from the API as invariant text, for example "2.5 kg". They are
  shown as is.
- API error messages (`ProblemDetails.detail`) are English text from the
  server.

## Decisions

1. **Mechanism:** `IStringLocalizer<T>` with `.resx` and the
   `RequestLocalization` middleware. Confirmed.
2. **Language selection:**
   - Order: culture cookie, then `Accept-Language`, then English.
   - Blazor Server fixes the culture per circuit, so a change goes through
     `/culture/set` and a page reload.
   - The picker stays hidden while only English exists.
3. **Languages:** English only for now. The structure and the pseudo-language
   make adding one later a matter of translation. Confirmed.
4. **API errors: stable codes from the API, wording in the client.**
   Confirmed; the API part is in this plan.
   - The API keeps `detail` in English for logs, the CLI and developers. It
     adds a machine-readable `errorCode`, a stable and specific name such as
     `ExternalIdAlreadyInUse` or `ArticleInactive`, plus the values the
     message needs in `parameters`.
   - The coarse `errorType` it already sends has only 7 values
     (`EntityNotFound`, `PermissionDenied`, `AccessDenied`, `Conflict`, ...).
     That is too coarse to say what went wrong.
   - Validation errors (`400`) carry a code per field too, for example
     `{ "field": "mass", "code": "MeasureInvalid", "parameters": { "units": "mg, g, kg, t, oz, lb" } }`,
     next to today's text, which stays for compatibility.
   - The web maps the code to a resource key (`ApiError_ExternalIdAlreadyInUse`)
     and fills the placeholders. The fallback chain is:
     1. the code;
     2. the `errorType` and status;
     3. the English `detail`;
     4. a generic message.

     A new API code shows a sensible message before the web knows it.
   - Why codes rather than translating in the API: the code is a stable
     contract, each client words it for its own context, and translations live
     only where the UI lives.
   - The alternative is to translate in the API (`Accept-Language` plus
     server `.resx`). It suits a public API with many thin clients, but it
     ties every message's wording to the server.
   - This is an API change, planned below in "API: error codes". The web side
     lands with the localization infrastructure and uses the fallback until the
     codes exist.
## Organization

### Resource files

- `src/Fargo.Web/Resources/`, with one resource class per area so a file
  stays reviewable:
  - `Common` (buttons, states, generic messages);
  - `Layout` (header, navigation, the New dialog);
  - `Articles` (list, details, edit, create wizard, help texts);
  - `References` (restricted and hidden references);
  - `Validation` (form messages).
- Each class is an empty marker type, for example `Resources.Articles`, with
  `Articles.resx` (English, the neutral resource) next to it.
  `Articles.pt-BR.resx` and others are added later.
- Key naming is `Area_Element_Meaning`, for example
  `Details_EditButton`, `Create_Step_Source_Pack`, `Help_Partitions_Title`
  and `Help_Partitions_P1`. Keys never contain the English text, so a reworded
  English string does not rename the key.

### Code changes

- **Program.cs:**
  - Add `AddLocalization(o => o.ResourcesPath = "Resources")`.
  - Add `RequestLocalizationOptions` with the supported cultures, `en` as the
    default, and the cookie, `Accept-Language` and default providers in that
    order.
  - Add `app.UseRequestLocalization()` before the Razor components.
- **App.razor:** `<html lang="@CultureInfo.CurrentUICulture.TwoLetterISOLanguageName">`.
- **Components:**
  - Inject `IStringLocalizer<Resources.X>` and replace literals with
    `L["Key"]`.
  - Shared components (`StatusMessage`, `EntityReference`,
    `PartitionPicker`, `ArticleSelectList`) take already-localized text, or
    localize their own fixed text from `Common`.
- **Sentences with values** use format strings in the resource file, for
  example `"{0} of {1} components are restricted."`.
  - Never build a sentence by joining fragments in code.
  - Plurals use separate keys per form, `..._One` and `..._Other`, chosen in
    one helper (`Plural(count, keyOne, keyOther)`). This is the smallest rule
    that is correct for English and Portuguese. Languages with more plural
    forms need ICU MessageFormat, which can be adopted later behind the same
    helper.
- **Help texts:**
  - `ArticleHelp` and `ReferenceHelp` stop holding English.
  - `HelpTopic` becomes a resource key prefix plus a paragraph count, and
    `InfoButton` resolves the paragraphs through the localizer.
  - The texts move to `Articles.resx` and `References.resx`.
- **Labels from enums** (`ArticleLabels.Type`, `Tracking`, `ReferenceHelp.Label`):
  - These become localizer lookups such as `ArticleType_Kit` and
    `Tracking_Event`.
  - The enum numbers stay as they are.
- **Validation messages:**
  - `DataAnnotations` attributes use `ErrorMessageResourceType =
    typeof(Resources.Validation)` and `ErrorMessageResourceName = "..."`.
  - `MeasureAttribute` and `IValidatableObject` rules read the same
    resources.
  - Unit lists such as "mg, g, kg" stay invariant: they are API tokens, not
    words.
- **Numbers and dates:**
  - Values typed by the user are sent to the API in the invariant culture.
    For example, the shelf-life days are already formatted invariant.
  - Values shown to the user are formatted with the current culture: stock
    figures, counts, page numbers and dates.
  - Measures from the API ("2.5 kg") are shown as the API wrote them, because
    their format is the API contract.
  - Number inputs (`FluentNumberField`) follow the browser locale.
- **Fluent UI's own texts.** Fluent v4 has an `IFluentLocalizer` for its
  built-in strings, such as the dialog close button and the search clear
  button. Register one that reads `Common.resx`.
- **The language picker:**
  - It goes in the header user area, next to Sign out, and lists the
    supported cultures by their native name ("English", "Português
    (Brasil)").
  - It is hidden while only one language is supported.

### Testing the organization

- **Pseudo-language:**
  - A generated `qps-Ploc` resource set (for example "[Ŝàvé !!!]") is
    enabled only in Development.
  - Switching to it shows every string that was missed, because those stay
    plain English. It also shows layouts that break with about 30% longer
    text.
- **Resource completeness test** (`Fargo.Web.Tests`):
  - Every key in each neutral `.resx` exists in every culture file, and the
    reverse.
  - Format placeholders (`{0}`, `{1}`) match between the neutral and the
    translated value.
  - No value is empty.
- **Hardcoded text check:**
  - A test scans `.razor` markup for text nodes and string attributes that
    should be localized: `Label`, `Title`, `Placeholder`, `aria-label`.
  - It fails on new literal English outside an allow list (symbols, units,
    API tokens).
  - It keeps the migration from slipping back.
- **Unit tests** that assert English texts, such as `ReferenceHelpTests` and
  `ArticleLabelsTests`, run with the `en` culture pinned and assert through
  the localizer, so they keep working when translations exist.

## API: error codes

### What the API does today (checked in the code)

- Errors are `ProblemDetails`. They carry an English `title` and `detail`, and
  `errorType` when the exception has one.
  `ProblemDetailsWriter` adds the extensions, and `ApplicationExceptionHandler`
  and `CoreExceptionHandler` build the problem.
- **Domain errors:** `throw new FargoCoreException(message, errorType)` appears
  about 85 times in `Fargo.Core`, each with its own English sentence and no
  code.
- **Application errors:** 10 exception types, such as
  `ActorPermissionDenied`, `ActorAccessDenied`, `EntityNotFound`,
  `ActorWithoutPartitionAccess` and `IdempotencyKeyReused`. Some already add
  structured extensions (`actorGuid`, `actionType`, `entityGuid`,
  `entityType`).
- **Value errors:** a bad name, external id or measure throws an
  `ArgumentException` (about 45 sites) inside a JSON converter. That becomes a
  `400` through `BadRequestExceptionHandler`, with the inner message as
  `detail` and no field name.

### Changes

1. **The code catalog** goes in `Fargo.Core.Common.FargoErrorCodes`.
   - Codes are stable string constants named `Area.Problem`, for example:
     - `Article.ExternalIdInUse`
     - `Article.Inactive`
     - `Article.KitComponentsTrackedDifferently`
     - `Partition.NoAccess`
     - `Value.MeasureInvalid`
     - `Value.TooLong`
   - Strings rather than an enum, so a client can show an unknown code and a
     new code is not a breaking change.
   - A code is never renamed or reused. A retired code stays documented as
     retired.
   - The catalog is published at `GET /v1/metadata/error-codes`, like the
     other catalogs, so clients and tests can list it.
2. **Exceptions carry the code and its values.**
   - `FargoCoreException` and `FargoApplicationException` gain `Code` and a
     coded constructor `(code, message, errorType)`.
   - An error that reports values gets its own exception class with those
     values as typed properties, for example
     `StockInsufficientFargoApplicationException(containerGuid, articleGuid,
     available, needed)`. The base exceptions carry no parameter dictionary.
     Core classes live in `Fargo.Core/Exceptions/<Area>`, application classes
     in `Fargo.Application/Exceptions/<Area>`, and JSON value classes next to
     the converters.
   - The exception handler of the API maps each class to its `parameters`
     (`ParametersOf` in `CoreExceptionHandler`, `ApplicationExceptionHandler`
     and `BadRequestExceptionHandler`), such as
     `{ "available": 2, "needed": 5 }`.
   - Existing constructors keep working. Without a code, the exception reports
     a generic one derived from `errorType`, for example
     `Generic.InvalidOperation`.
   - The 85 core throw sites move to coded constructors in batches by area,
     articles first, since the web uses them now. A throw site's English
     message stays, so logs and the CLI read the same.
3. **The problem response** gains two extensions next to the existing
   `errorType`:
   - `errorCode`: the code.
   - `parameters`: the values. Only values the caller may see, never data
     from entities the caller cannot access.
4. **Validation errors carry a code per field.**
   - Value objects and converters raise a `FargoValueException` that names
     the field, the code and the parameters, instead of a bare
     `ArgumentException`. Examples: `Value.MeasureInvalid` with `units`, and
     `Value.TooLong` with `maxLength`.
   - `400` responses keep today's `errors` map (field to English messages)
     for compatibility, and add
     `errorDetails: [{ "field": "mass", "code": "Value.MeasureInvalid", "parameters": { "units": "mg, g, kg, t, oz, lb" } }]`.
5. **OpenAPI and the client.**
   - The `ProblemDetails` schema documents `errorCode`, `parameters` and
     `errorDetails`.
   - `Fargo.Client`'s `FargoProblemDetails` gains `ErrorCode`, `Parameters`
     and `ErrorDetails`, read from its extension data, so every client gets
     them without parsing JSON.
   - Regenerate the OpenAPI document and the Kiota client.
6. **CLI and MCP.** No change in behavior: they keep showing `detail`. The CLI
   can print the code in `--verbose`.
7. **Docs.**
   - `docs/web-api/overview.md` gets an "Error codes" section on the
     extensions and the fallback rule.
   - `docs/web-api/error-codes.md` holds the catalog table: code, status,
     meaning and parameters.

### API tests

- Each handler writes `errorCode` and `parameters`, and the uncoded fallback
  is `Generic.<ErrorType>`.
- Value errors produce `errorDetails` with the field, code and parameters, and
  the `errors` map is still there.
- **Catalog test:** every constant in `FargoErrorCodes` is listed in
  `docs/web-api/error-codes.md`, and the reverse. This follows the existing
  test that every idempotent command is documented.
- **Contract test** in `Fargo.Client.Tests`: `FargoProblemDetails` reads the
  three extensions from a sample response.

## Web: showing API errors

- **`Common/ApiErrors`** turns a `FargoApiException` into a localized message.
  It tries, in order:
  1. `ApiError_<code>` with its parameters;
  2. a message per `errorType` and status;
  3. the English `detail`;
  4. a generic message.
- **Field errors.** `ServerValidation.Apply` reads `errorDetails` codes, puts
  the localized message on the field, and falls back to the `errors` text.
- **Existing hand-written messages** move to this resolver, so every screen
  words API errors the same way. Examples: "you do not have permission, or no
  access to one of the partitions", "the server rejected the values".
- **Tests:**
  - a known code with parameters gives the localized text;
  - an unknown code falls back to `errorType`, then to `detail`;
  - a field code lands on the right field.
## Delivery

Delivery is in small steps, each one shippable, with English only. The web
and API tracks can run in parallel. The web works with the fallbacks until the
codes arrive.

**Web**

1. Infrastructure: localization services, the middleware, the `lang`
   attribute, the culture endpoint and cookie, the plural helper, the
   pseudo-language, the completeness test, and `ApiErrors` with the fallback
   chain.
2. Layout and common components move to resources.
3. Articles (list, details, edit) move to resources.
4. Article create wizard, help texts and validation move to resources.
5. The hardcoded-text check is turned on, so new screens must be localized.

**API**

1. The catalog, the `Code` and `Parameters` on the exceptions, the `errorCode`
   and `parameters` extensions with the generic fallback, the metadata
   endpoint, the client helpers, the docs page and the catalog test.
2. Article and partition errors get specific codes, because the web uses them
   now.
3. Value errors get `errorDetails` with field codes.
4. The remaining areas (items, stock, users, groups, service accounts,
   settings, supply orders), one batch per area.

**Later**

- The first translation and the language picker, when a second language is
  decided.

Each step updates the `fargo-web` skill if the conventions change, and the API
steps update `docs/web-api`.
## Risks

- **Size.** Every screen is touched. Moving in steps keeps each diff
  reviewable. The pseudo-language makes it easy to see what is left.
- **API text.** Until a throw site has a code, the web shows the `errorType`
  message or the English `detail`. Migrating articles first covers what users
  meet today.
- **Code stability.** Codes become a public contract. Review new codes like
  API changes, never rename them, and keep the catalog test strict.
- **Parameters leaking data.** A parameter must never carry a name or value
  from an entity the caller cannot access. Review this per code, like the
  restricted references.
- **Blazor Server culture.** The culture is fixed per circuit, so changing the
  language needs a page reload. Unsaved form input is lost, so the picker must
  ask first, like other navigation.
- **Plural rules.** The `_One` and `_Other` keys are enough for English and
  Portuguese. Some other languages would need ICU messages later.
